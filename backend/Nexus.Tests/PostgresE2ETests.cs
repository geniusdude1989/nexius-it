using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.Versioning;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Agent.Collectors;
using Nexus.Agent.Security;
using Nexus.Application.DTOs;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Tests;

[SupportedOSPlatform("windows")]
public class PostgresE2ETests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PostgresE2ETests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task EndToEnd_RealHostEnrollment_IdentityRetention_TelemetryAndOverview()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        // 1. Unauthenticated agent call must be rejected
        var unauthHb = await client.PostAsJsonAsync("/api/v1/agent/heartbeat",
            new HeartbeatIngestRequest("127.0.0.1", "1.0.0", 10, DateTimeOffset.UtcNow));
        Assert.Equal(HttpStatusCode.Unauthorized, unauthHb.StatusCode);

        // 2. Admin login against real PostgreSQL
        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("admin", "NexusAdmin!2026"));
        loginRes.EnsureSuccessStatusCode();
        var login = await loginRes.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login?.AccessToken);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);

        // 3. Create enrollment token for HQ branch
        var hqBranchId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var tokenRes = await client.PostAsJsonAsync("/api/v1/agent/enroll-tokens",
            new CreateEnrollmentTokenRequest(hqBranchId, "E2E Test Token", MaxUses: 2, ExpiresInHours: 1));
        tokenRes.EnsureSuccessStatusCode();
        var enrollToken = await tokenRes.Content.ReadFromJsonAsync<CreateEnrollmentTokenResponse>();
        Assert.NotNull(enrollToken);

        // 4. Collect REAL hardware/OS/disk/NIC/software from this Windows host
        var hw = new WindowsHardwareCollector().Collect();
        var storageNet = new WindowsStorageAndNetworkCollector();
        var os = storageNet.CollectOs();
        var disks = storageNet.CollectDisks();
        var volumes = storageNet.CollectVolumes();
        var nics = storageNet.CollectNetworkInterfaces();
        var software = storageNet.CollectInstalledSoftware();

        var idStore = new AgentIdentityStore(Path.Combine(Path.GetTempPath(), $"nexus-e2e-{Guid.NewGuid():N}"));
        var (key, csrPem) = idStore.CreateKeyPairAndCsr(hw.Hostname);

        Guid enrolledDeviceId;
        string certPem;
        using (key)
        {
            var enrollReq = new AgentEnrollRequest(
                enrollToken!.RawToken,
                csrPem,
                hw.HardwareFingerprintHash,
                hw.Hostname,
                "192.168.10.50",
                nics.FirstOrDefault()?.MacAddress,
                "1.0.0");

            var enrollRes = await client.PostAsJsonAsync("/api/v1/agent/enroll", enrollReq);
            enrollRes.EnsureSuccessStatusCode();
            var enrolled = await enrollRes.Content.ReadFromJsonAsync<AgentEnrollResponse>();
            Assert.NotNull(enrolled);
            enrolledDeviceId = enrolled!.DeviceId;
            certPem = enrolled.CertificatePem;

            // 5. Re-enroll same hardware with DIFFERENT IP & Hostname -> must keep SAME DeviceId!
            var reEnrollReq = enrollReq with
            {
                Hostname = hw.Hostname + "-RENAMED",
                PrimaryIpAddress = "10.20.30.40"
            };
            var reEnrollRes = await client.PostAsJsonAsync("/api/v1/agent/enroll", reEnrollReq);
            reEnrollRes.EnsureSuccessStatusCode();
            var reEnrolled = await reEnrollRes.Content.ReadFromJsonAsync<AgentEnrollResponse>();
            Assert.Equal(enrolledDeviceId, reEnrolled!.DeviceId);
        }

        // 6. Send real heartbeat, inventory, and live performance sample with signed device cert
        using var deviceCert = X509Certificate2.CreateFromPem(certPem);
        var arrCertHeader = Convert.ToBase64String(deviceCert.RawData);

        using var agentClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        agentClient.DefaultRequestHeaders.Add("X-ARR-ClientCert", arrCertHeader);

        var hbRes = await agentClient.PostAsJsonAsync("/api/v1/agent/heartbeat",
            new HeartbeatIngestRequest("10.20.30.40", "1.0.0", os.UptimeSeconds, DateTimeOffset.UtcNow));
        hbRes.EnsureSuccessStatusCode();

        var invPayload = new InventoryIngestRequest(
            Guid.NewGuid(),
            "1.0.0",
            new HardwareIngestDto(hw.HardwareFingerprintHash, hw.Hostname, hw.Manufacturer, hw.Model, hw.SerialNumber, hw.SmbiosUuid, hw.CpuModel, hw.CpuCores, hw.LogicalProcessors, hw.TotalRamBytes, hw.Motherboard, hw.BiosVersion, hw.GpuModel),
            new OsIngestDto(os.Name, os.Edition, os.Version, os.BuildNumber, os.Architecture, os.UptimeSeconds, os.LastBootAt),
            disks.Select(d => new DiskIngestDto(d.Model, d.SerialNumber, d.InterfaceType, d.CapacityBytes, d.SmartHealthStatus)).ToList(),
            volumes.Select(v => new VolumeIngestDto(v.DriveLetter, v.Label, v.FileSystem, v.TotalBytes, v.UsedBytes, v.FreeBytes, v.FreePercent)).ToList(),
            nics.Select(n => new NetworkInterfaceIngestDto(n.Name, n.Description, n.MacAddress, n.IPv4Address, n.IPv6Address, n.Gateway, n.DnsServers, n.LinkSpeedBps, n.OperationalStatus, n.BytesReceived, n.BytesSent, n.InterfaceErrors)).ToList(),
            software.Select(s => new SoftwareIngestDto(s.Name, s.Version, s.Publisher, s.InstallDate)).ToList(),
            DateTimeOffset.UtcNow);

        var invRes = await agentClient.PostAsJsonAsync("/api/v1/agent/inventory", invPayload);
        invRes.EnsureSuccessStatusCode();

        using var perf = new WindowsPerformanceCollector(storageNet);
        await Task.Delay(300);
        var sample = perf.Sample();
        var metricRes = await agentClient.PostAsJsonAsync("/api/v1/agent/metrics/batch",
            new PerformanceMetricIngestRequest(
                sample.BatchId, sample.CpuUsagePercent, sample.RamUsedBytes, sample.RamAvailableBytes,
                sample.RamUsagePercent, sample.DiskReadBytesPerSec, sample.DiskWriteBytesPerSec,
                sample.DiskQueueLength, sample.NetworkRxBytesPerSec, sample.NetworkTxBytesPerSec,
                sample.Volumes.Select(v => new VolumeIngestDto(v.DriveLetter, v.Label, v.FileSystem, v.TotalBytes, v.UsedBytes, v.FreeBytes, v.FreePercent)).ToList(),
                sample.RecordedAtUtc));
        metricRes.EnsureSuccessStatusCode();

        // 7. Verify dashboard overview & device metrics reflect real PostgreSQL data
        var overview = await client.GetFromJsonAsync<DashboardOverviewDto>("/api/v1/dashboard/overview");
        Assert.NotNull(overview);
        Assert.True(overview!.TotalAssets >= 1);

        var metrics = await client.GetFromJsonAsync<List<MetricPointDto>>($"/api/v1/devices/{enrolledDeviceId}/metrics?hours=1");
        Assert.NotNull(metrics);
        Assert.NotEmpty(metrics!);

        var detailRes = await client.GetAsync($"/api/v1/devices/{enrolledDeviceId}");
        detailRes.EnsureSuccessStatusCode();
        var detailJson = await detailRes.Content.ReadAsStringAsync();
        Assert.Contains(hw.Hostname, detailJson);

        // Cleanup test records from PostgreSQL
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var dev = await db.Devices.FirstOrDefaultAsync(d => d.Id == enrolledDeviceId);
        if (dev is not null) db.Devices.Remove(dev);
        var tok = await db.EnrollmentTokens.FirstOrDefaultAsync(t => t.Id == enrollToken.Id);
        if (tok is not null) db.EnrollmentTokens.Remove(tok);
        await db.SaveChangesAsync();
    }
}
