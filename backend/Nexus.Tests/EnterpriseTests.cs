using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Application.DTOs;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Tests;

public class EnterpriseTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public EnterpriseTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Enterprise_IncidentsMaintenanceAndReports_WorkEndToEnd()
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

        Guid deviceId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
            var dev = new Device
            {
                BranchId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Hostname = "ENT-TEST-PC"
            };
            db.Devices.Add(dev);
            await db.SaveChangesAsync();
            deviceId = dev.Id;
        }

        Guid incidentId = Guid.Empty;
        try
        {
            // Incident create & resolve
            var incRes = await client.PostAsJsonAsync("/api/v1/incidents",
                new CreateIncidentRequest(deviceId, null, "Switch uplink flap", "Observed packet drops", AlertSeverity.Warning));
            incRes.EnsureSuccessStatusCode();
            var inc = await incRes.Content.ReadFromJsonAsync<IncidentDto>();
            Assert.NotNull(inc);
            incidentId = inc!.Id;

            var resInc = await client.PostAsJsonAsync($"/api/v1/incidents/{incidentId}/resolve",
                new ResolveIncidentRequest("Replaced patch cable"));
            resInc.EnsureSuccessStatusCode();

            // Maintenance schedule & complete
            var maintRes = await client.PostAsJsonAsync("/api/v1/maintenance",
                new CreateMaintenanceRequest(deviceId, "Preventive", "Dust cleaning & thermal check", null, DateTimeOffset.UtcNow.AddDays(1)));
            maintRes.EnsureSuccessStatusCode();
            var maint = await maintRes.Content.ReadFromJsonAsync<MaintenanceDto>();
            Assert.NotNull(maint);

            var compRes = await client.PostAsync($"/api/v1/maintenance/{maint!.Id}/complete", null);
            compRes.EnsureSuccessStatusCode();

            // Real Excel (.xlsx) report
            var xlsxBytes = await client.GetByteArrayAsync("/api/v1/reports/assets/excel");
            Assert.True(xlsxBytes.Length > 100);
            Assert.Equal((byte)'P', xlsxBytes[0]);
            Assert.Equal((byte)'K', xlsxBytes[1]);

            // Real PDF report
            var pdfBytes = await client.GetByteArrayAsync("/api/v1/reports/assets/pdf");
            Assert.True(pdfBytes.Length > 100);
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(pdfBytes, 0, 5));

            // DB Backups PDF + Storage Excel + Incidents PDF + Firewall PDF
            var dbPdf = await client.GetByteArrayAsync("/api/v1/reports/db-backups/pdf");
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(dbPdf, 0, 5));

            var incPdf = await client.GetByteArrayAsync("/api/v1/reports/incidents/pdf");
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(incPdf, 0, 5));

            var storageXlsx = await client.GetByteArrayAsync("/api/v1/reports/storage/excel");
            Assert.Equal((byte)'P', storageXlsx[0]);
            Assert.Equal((byte)'K', storageXlsx[1]);
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
            if (incidentId != Guid.Empty)
            {
                var inc = await db.Incidents.FirstOrDefaultAsync(i => i.Id == incidentId);
                if (inc is not null) db.Incidents.Remove(inc);
            }
            var dev = await db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
            if (dev is not null) db.Devices.Remove(dev);
            await db.SaveChangesAsync();
        }
    }
}
