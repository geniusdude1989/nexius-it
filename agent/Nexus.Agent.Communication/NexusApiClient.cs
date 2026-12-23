using System.Net.Security;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Nexus.Agent.Security;

namespace Nexus.Agent.Communication;

public sealed record AgentEnrollPayload(
    string EnrollmentToken,
    string CsrPem,
    string HardwareFingerprintHash,
    string Hostname,
    string? PrimaryIpAddress,
    string? PrimaryMacAddress,
    string? AgentVersion);

public sealed record AgentEnrollResult(
    Guid DeviceId,
    string CertificatePem,
    string CaCertificatePem,
    DateTimeOffset ExpiresAt,
    AgentPolicyResult Policy);

public sealed record AgentPolicyResult(
    int HeartbeatIntervalSeconds,
    int MetricsIntervalSeconds,
    int InventoryIntervalHours);

public sealed class NexusApiClient : IDisposable
{
    private readonly AgentIdentityStore _identityStore;
    private readonly OfflineTelemetryBuffer _buffer;
    private readonly ILogger<NexusApiClient> _logger;
    private HttpClient? _client;
    private int _consecutiveFailures;

    public NexusApiClient(
        AgentIdentityStore identityStore,
        OfflineTelemetryBuffer buffer,
        ILogger<NexusApiClient> logger)
    {
        _identityStore = identityStore;
        _buffer = buffer;
        _logger = logger;
    }

    [SupportedOSPlatform("windows")]
    public async Task<bool> EnrollAsync(
        string serverUrl,
        string enrollmentToken,
        string hardwareFingerprintHash,
        string hostname,
        string? primaryIp,
        string? primaryMac,
        string agentVersion,
        CancellationToken ct = default)
    {
        var (key, csrPem) = _identityStore.CreateKeyPairAndCsr(hostname);
        using (key)
        {
            using var http = new HttpClient { BaseAddress = new Uri(serverUrl.TrimEnd('/')) };
            var payload = new AgentEnrollPayload(
                enrollmentToken, csrPem, hardwareFingerprintHash, hostname, primaryIp, primaryMac, agentVersion);

            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await http.PostAsync("/api/v1/agent/enroll", content, ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                _logger.LogError("Enrollment failed ({Status}): {Body}", response.StatusCode, body);
                return false;
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            var result = JsonSerializer.Deserialize<AgentEnrollResult>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (result is null) return false;

            var state = new AgentIdentityState
            {
                DeviceId = result.DeviceId,
                ServerUrl = serverUrl.TrimEnd('/'),
                CaCertificatePem = result.CaCertificatePem,
                HeartbeatIntervalSeconds = result.Policy.HeartbeatIntervalSeconds,
                MetricsIntervalSeconds = result.Policy.MetricsIntervalSeconds,
                InventoryIntervalHours = result.Policy.InventoryIntervalHours
            };

            _identityStore.SaveEnrollment(state, result.CertificatePem, key);
            _client?.Dispose();
            _client = null;
            return true;
        }
    }

    [SupportedOSPlatform("windows")]
    public async Task<bool> SendOrBufferAsync<T>(string endpoint, T payload, Guid batchId, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(payload);
        var client = GetOrCreateMtlsClient();
        if (client is null)
        {
            await _buffer.EnqueueAsync(endpoint, json, batchId, ct);
            return false;
        }

        try
        {
            using var req = BuildSignedRequest(HttpMethod.Post, endpoint, json);
            var response = await client.SendAsync(req, ct);
            if (response.IsSuccessStatusCode)
            {
                _consecutiveFailures = 0;
                return true;
            }

            _logger.LogWarning("Server returned {Status} for {Endpoint}; buffering payload.", response.StatusCode, endpoint);
        }
        catch (Exception ex)
        {
            _consecutiveFailures++;
            _logger.LogWarning(ex, "Network error sending to {Endpoint}; buffering payload (failures={Count}).", endpoint, _consecutiveFailures);
        }

        await _buffer.EnqueueAsync(endpoint, json, batchId, ct);
        return false;
    }

    [SupportedOSPlatform("windows")]
    public async Task<int> FlushBufferAsync(CancellationToken ct = default)
    {
        var client = GetOrCreateMtlsClient();
        if (client is null) return 0;

        var sentCount = 0;
        while (!ct.IsCancellationRequested)
        {
            var batch = await _buffer.PeekBatchAsync(25, ct);
            if (batch.Count == 0) break;

            var ackIds = new List<long>();
            foreach (var item in batch)
            {
                try
                {
                    using var req = BuildSignedRequest(HttpMethod.Post, item.Endpoint, item.PayloadJson);
                    var resp = await client.SendAsync(req, ct);
                    if (resp.IsSuccessStatusCode)
                    {
                        ackIds.Add(item.Id);
                        sentCount++;
                    }
                    else
                    {
                        break;
                    }
                }
                catch
                {
                    break;
                }
            }

            if (ackIds.Count > 0)
            {
                await _buffer.DeleteBatchAsync(ackIds, ct);
            }

            if (ackIds.Count < batch.Count)
            {
                break;
            }
        }

        return sentCount;
    }

    public TimeSpan GetNextBackoffDelay()
    {
        if (_consecutiveFailures <= 0) return TimeSpan.Zero;
        var baseSeconds = Math.Min(300, 5 * Math.Pow(2, Math.Min(6, _consecutiveFailures - 1)));
        var jitterMs = Random.Shared.Next(0, 1500);
        return TimeSpan.FromSeconds(baseSeconds) + TimeSpan.FromMilliseconds(jitterMs);
    }

    [SupportedOSPlatform("windows")]
    private HttpClient? GetOrCreateMtlsClient()
    {
        if (_client is not null) return _client;
        var state = _identityStore.LoadState();
        var cert = _identityStore.LoadClientCertificate();
        if (state is null || cert is null || string.IsNullOrWhiteSpace(state.ServerUrl))
        {
            return null;
        }

        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10),
            SslOptions = new SslClientAuthenticationOptions
            {
                ClientCertificates = new X509CertificateCollection { cert }
            }
        };

        _client = new HttpClient(handler)
        {
            BaseAddress = new Uri(state.ServerUrl),
            Timeout = TimeSpan.FromSeconds(15)
        };
        return _client;
    }

    [SupportedOSPlatform("windows")]
    private HttpRequestMessage BuildSignedRequest(HttpMethod method, string endpoint, string jsonBody)
    {
        var req = new HttpRequestMessage(method, endpoint)
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
        };

        var state = _identityStore.LoadState();
        var cert = _identityStore.LoadClientCertificate();
        if (state is not null && cert is not null)
        {
            using var ecdsa = cert.GetECDsaPrivateKey();
            if (ecdsa is not null)
            {
                var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var payload = Encoding.UTF8.GetBytes($"{state.DeviceId:D}|{ts}|{method.Method}|{endpoint}");
                var sig = ecdsa.SignData(payload, HashAlgorithmName.SHA256);

                req.Headers.Add("X-Nexus-Device-Id", state.DeviceId.ToString("D"));
                req.Headers.Add("X-Nexus-Cert-Thumbprint", cert.Thumbprint);
                req.Headers.Add("X-Nexus-Timestamp", ts.ToString());
                req.Headers.Add("X-Nexus-Signature", Convert.ToBase64String(sig));
            }
        }

        return req;
    }

    public void Dispose() => _client?.Dispose();
}
