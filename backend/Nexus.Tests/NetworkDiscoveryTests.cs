using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Application.DTOs;
using Nexus.Infrastructure.Network;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Tests;

public class NetworkDiscoveryTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public NetworkDiscoveryTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public void CidrRangeHelper_ExpandsValidSubnetsAndRejectsOversized()
    {
        Assert.Equal(254, CidrRangeHelper.ExpandIpv4Cidr("192.168.1.0/24").Count);
        Assert.Equal(2, CidrRangeHelper.ExpandIpv4Cidr("10.0.0.0/30").Count);
        Assert.Single(CidrRangeHelper.ExpandIpv4Cidr("127.0.0.1/32"));
        Assert.Throws<ArgumentException>(() => CidrRangeHelper.ExpandIpv4Cidr("10.0.0.0/16"));
    }

    [Fact]
    public async Task DiscoveryScan_DiscoversLocalhostAndStoresInPostgresWithoutFakeEdges()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("admin", "NexusAdmin!2026"));
        loginRes.EnsureSuccessStatusCode();
        var login = await loginRes.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);

        var hqBranchId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var scanRes = await client.PostAsJsonAsync("/api/v1/discovery/scans",
            new StartDiscoveryScanRequest(hqBranchId, "127.0.0.1/32", SnmpCommunity: null));
        scanRes.EnsureSuccessStatusCode();

        var scan = await scanRes.Content.ReadFromJsonAsync<DiscoveryScanDto>();
        Assert.NotNull(scan);
        Assert.Equal("Completed", scan!.Status);
        Assert.Equal(1, scan.DevicesFound);

        var topo = await client.GetFromJsonAsync<TopologyGraphDto>($"/api/v1/topology?branchId={hqBranchId}");
        Assert.NotNull(topo);
        Assert.Contains(topo!.Nodes, n => n.IpAddress == "127.0.0.1");
        Assert.Empty(topo.Edges); // Never invent edges without LLDP/MAC-table evidence

        var diag = await client.GetFromJsonAsync<NetworkDiagnosticsDto>("/api/v1/network-monitoring/diagnostics");
        Assert.NotNull(diag);
        Assert.True(diag!.DnsResolutionHealthy);

        // Cleanup test records
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var dev = await db.NetworkDevices.FirstOrDefaultAsync(d => d.BranchId == hqBranchId && d.IpAddress == "127.0.0.1");
        if (dev is not null) db.NetworkDevices.Remove(dev);
        var scanEntity = await db.DiscoveryScans.FirstOrDefaultAsync(s => s.Id == scan.Id);
        if (scanEntity is not null) db.DiscoveryScans.Remove(scanEntity);
        await db.SaveChangesAsync();
    }
}
