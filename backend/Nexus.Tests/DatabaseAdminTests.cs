using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Application.DTOs;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Database;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Tests;

public class DatabaseAdminTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public DatabaseAdminTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task DatabaseAdmin_SafeBackupSafeRepairAndPhenixDiagnose_WorkWithoutInterruptingDb()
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

        // 1. Live PostgreSQL health check
        var status = await client.GetFromJsonAsync<DbHealthStatusDto>("/api/v1/db-admin/status");
        Assert.NotNull(status);
        Assert.Equal("nexus_it", status!.DatabaseName);
        Assert.True(status.SizeBytes > 0);

        // 2. Real non-blocking pg_dump -Fc + pg_restore --list verification
        var backupRes = await client.PostAsync("/api/v1/db-admin/backup", null);
        backupRes.EnsureSuccessStatusCode();
        var backup = await backupRes.Content.ReadFromJsonAsync<BackupHistory>();
        Assert.NotNull(backup);
        Assert.Equal("Verified", backup!.Status);
        Assert.True(backup.FileSizeBytes > 0);
        Assert.True(File.Exists(backup.FilePath));

        // 3. Real non-blocking VACUUM (ANALYZE) safe repair (creates verified backup first)
        var repairRes = await client.PostAsync("/api/v1/db-admin/safe-repair", null);
        repairRes.EnsureSuccessStatusCode();

        // 4. Real Phenix ERP connectivity diagnostic against live PostgreSQL port 5432
        var diagRes = await client.PostAsJsonAsync("/api/v1/db-admin/phenix-diagnose",
            new { targetHost = "127.0.0.1", port = 5432, engine = "PostgreSQL" });
        diagRes.EnsureSuccessStatusCode();
        var diag = await diagRes.Content.ReadFromJsonAsync<PhenixDiagnosticResultDto>();
        Assert.NotNull(diag);
        Assert.True(diag!.TcpPortOpen);

        // Cleanup test backup files created during test
        if (File.Exists(backup.FilePath)) File.Delete(backup.FilePath);
    }
}
