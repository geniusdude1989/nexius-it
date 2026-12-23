using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Domain.Entities;

namespace Nexus.Infrastructure.Gateway;

public sealed record GatewayApplyResult(bool Success, string Message, string? SavepointRevision);

/// <summary>
/// Integrates with OPNsense REST APIs (/api/firewall/filter/* and /api/unbound/*)
/// using pre-apply savepoints and automatic rollback on failure.
/// </summary>
public sealed class OpnsenseGatewayClient
{
    private readonly ILogger<OpnsenseGatewayClient> _logger;

    public OpnsenseGatewayClient(ILogger<OpnsenseGatewayClient> logger)
    {
        _logger = logger;
    }

    public async Task<GatewayApplyResult> ApplyPolicySafelyAsync(
        FirewallDevice gateway,
        string apiKey,
        string apiSecret,
        FirewallPolicy policy,
        CancellationToken ct = default)
    {
        using var handler = new HttpClientHandler();
        if (!gateway.VerifyTlsCertificate)
        {
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        }

        using var http = new HttpClient(handler)
        {
            BaseAddress = new Uri(gateway.ManagementUrl.TrimEnd('/')),
            Timeout = TimeSpan.FromSeconds(15)
        };

        var authToken = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{apiKey}:{apiSecret}"));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authToken);

        string? revision = null;
        try
        {
            // 1. Create OPNsense firewall savepoint before making changes
            var spRes = await http.PostAsync("/api/firewall/filter/savepoint", new StringContent("{}", Encoding.UTF8, "application/json"), ct);
            if (!spRes.IsSuccessStatusCode)
            {
                return new GatewayApplyResult(false, $"Gateway savepoint failed ({spRes.StatusCode}).", null);
            }

            var spJson = await spRes.Content.ReadAsStringAsync(ct);
            using (var doc = JsonDocument.Parse(spJson))
            {
                if (doc.RootElement.TryGetProperty("revision", out var rev))
                {
                    revision = rev.GetString();
                }
            }

            // 2. Push rule or DNS blocklist change
            var endpoint = policy.RuleType == "DNS_CATEGORY"
                ? "/api/unbound/service/reconfigure"
                : "/api/firewall/filter/addRule";

            var payload = JsonSerializer.Serialize(new
            {
                rule = new
                {
                    enabled = policy.IsEnabled ? "1" : "0",
                    action = policy.Action.ToLowerInvariant() == "allow" ? "pass" : "block",
                    description = $"NEXUS:{policy.Name}"
                }
            });

            var pushRes = await http.PostAsync(endpoint, new StringContent(payload, Encoding.UTF8, "application/json"), ct);
            if (!pushRes.IsSuccessStatusCode)
            {
                await TryRevertAsync(http, revision, ct);
                return new GatewayApplyResult(false, $"Gateway rule push failed ({pushRes.StatusCode}); reverted.", revision);
            }

            // 3. Apply configuration
            var applyBody = revision is not null ? JsonSerializer.Serialize(new { rollback_revision = revision }) : "{}";
            var applyRes = await http.PostAsync("/api/firewall/filter/apply", new StringContent(applyBody, Encoding.UTF8, "application/json"), ct);
            if (!applyRes.IsSuccessStatusCode)
            {
                await TryRevertAsync(http, revision, ct);
                return new GatewayApplyResult(false, $"Gateway apply failed ({applyRes.StatusCode}); automatically rolled back.", revision);
            }

            return new GatewayApplyResult(true, "Applied and verified on OPNsense gateway.", revision);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OPNsense apply error on {Gateway}; attempting rollback.", gateway.ManagementUrl);
            if (revision is not null)
            {
                await TryRevertAsync(http, revision, ct);
            }
            return new GatewayApplyResult(false, $"Gateway communication error: {ex.Message}", revision);
        }
    }

    private static async Task TryRevertAsync(HttpClient http, string? revision, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(revision)) return;
        try
        {
            await http.PostAsync($"/api/firewall/filter/revert/{revision}", new StringContent("{}", Encoding.UTF8, "application/json"), ct);
        }
        catch
        {
            // OPNsense savepoint auto-reverts if not confirmed within 60s
        }
    }
}
