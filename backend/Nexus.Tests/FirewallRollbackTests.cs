using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Application.DTOs;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Tests;

public class FirewallRollbackTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public FirewallRollbackTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task FirewallPolicy_SavepointAndRollback_RestoresPreviousSnapshot()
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
        var gwRes = await client.PostAsJsonAsync("/api/v1/firewall/gateways",
            new RegisterFirewallGatewayRequest(hqBranchId, "OPNsense-Test-GW", "OPNsense", "https://127.0.0.1:19443", "key", "secret", false));
        gwRes.EnsureSuccessStatusCode();
        var gw = await gwRes.Content.ReadFromJsonAsync<FirewallGatewayDto>();
        Assert.NotNull(gw);

        try
        {
            var polRes = await client.PostAsJsonAsync("/api/v1/firewall/policies",
                new CreateFirewallPolicyRequest(gw!.Id, "Block-Streaming-WorkHours", "Block video streaming", "Branch", "STREAMING_LIMIT", "{\"category\":\"VideoStreaming\"}", "Block", 50));
            polRes.EnsureSuccessStatusCode();
            var pol = await polRes.Content.ReadFromJsonAsync<FirewallPolicyDto>();
            Assert.NotNull(pol);

            // Attempt apply to unreachable test gateway -> must fail safely (502) and record FAILED_ROLLBACK snapshot
            var applyRes = await client.PostAsync($"/api/v1/firewall/policies/{pol!.Id}/apply", null);
            Assert.Equal(System.Net.HttpStatusCode.BadGateway, applyRes.StatusCode);

            // Explicit rollback to v1 snapshot must succeed
            var rbRes = await client.PostAsync($"/api/v1/firewall/policies/{pol.Id}/rollback", null);
            rbRes.EnsureSuccessStatusCode();
        }
        finally
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
            var entity = await db.FirewallDevices.FirstOrDefaultAsync(g => g.Id == gw!.Id);
            if (entity is not null) db.FirewallDevices.Remove(entity);
            await db.SaveChangesAsync();
        }
    }
}
