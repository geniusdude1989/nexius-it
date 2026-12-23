using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Application.DTOs;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Tests;

public class RemoteSupportTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public RemoteSupportTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task RemoteSupport_SessionLifecycle_CreatesAndEndsAuditedSession()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        // Unauthenticated must be rejected
        var unauth = await client.GetAsync("/api/v1/remote-sessions");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        var loginRes = await client.PostAsJsonAsync("/api/v1/auth/login",
            new LoginRequest("admin", "NexusAdmin!2026"));
        loginRes.EnsureSuccessStatusCode();
        var login = await loginRes.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);

        // Create temporary device in PostgreSQL
        Guid deviceId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
            var dev = new Device
            {
                BranchId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Hostname = "REMOTE-TEST-PC",
                IsAgentManaged = true
            };
            db.Devices.Add(dev);
            await db.SaveChangesAsync();
            deviceId = dev.Id;
        }

        try
        {
            var startRes = await client.PostAsJsonAsync("/api/v1/remote-sessions",
                new StartRemoteSessionRequest(deviceId, "Unit test verification"));
            startRes.EnsureSuccessStatusCode();
            var session = await startRes.Content.ReadFromJsonAsync<RemoteSessionDto>();
            Assert.NotNull(session);
            Assert.Equal("Active", session!.Status);

            var endRes = await client.PostAsync($"/api/v1/remote-sessions/{session.Id}/end", null);
            endRes.EnsureSuccessStatusCode();

            var list = await client.GetFromJsonAsync<List<RemoteSessionDto>>("/api/v1/remote-sessions");
            Assert.Contains(list!, s => s.Id == session.Id && s.Status == "Ended");
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
            var dev = await db.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
            if (dev is not null) db.Devices.Remove(dev);
            await db.SaveChangesAsync();
        }
    }
}
