using System.Runtime.Versioning;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;
using Nexus.Agent.Security;

namespace Nexus.Agent.Communication;

[SupportedOSPlatform("windows")]
public sealed class RemoteSupportRelayClient : IAsyncDisposable
{
    private readonly AgentIdentityStore _identityStore;
    private readonly RemoteSupportExecutor _executor = new();
    private readonly ILogger<RemoteSupportRelayClient> _logger;
    private HubConnection? _connection;

    public RemoteSupportRelayClient(AgentIdentityStore identityStore, ILogger<RemoteSupportRelayClient> logger)
    {
        _identityStore = identityStore;
        _logger = logger;
    }

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        var state = _identityStore.LoadState();
        var cert = _identityStore.LoadClientCertificate();
        if (state is null || cert is null) return;

        _connection = new HubConnectionBuilder()
            .WithUrl($"{state.ServerUrl}/hubs/remote", options =>
            {
                options.ClientCertificates ??= new System.Security.Cryptography.X509Certificates.X509CertificateCollection();
                options.ClientCertificates.Add(cert);
            })
            .WithAutomaticReconnect(new[] { TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30) })
            .Build();

        _connection.Reconnected += async _ =>
        {
            try
            {
                await _connection.InvokeAsync("RegisterAgent", state.DeviceId, cert.Thumbprint, ct);
            }
            catch { }
        };

        _connection.On<Guid, string>("ExecuteCommand", async (sessionId, command) =>
        {
            try
            {
                var (stdout, stderr, exitCode) = await _executor.ExecutePowerShellAsync(command, ct);
                await _connection.InvokeAsync("DeliverCommandResult", sessionId, stdout, stderr, exitCode, ct);
            }
            catch (Exception ex)
            {
                await _connection.InvokeAsync("DeliverCommandResult", sessionId, string.Empty, ex.Message, -1, ct);
            }
        });

        _connection.On<Guid>("ListProcesses", async (sessionId) =>
        {
            var procs = _executor.ListProcesses();
            await _connection.InvokeAsync("DeliverProcessList", sessionId, procs, ct);
        });

        _connection.On<Guid, int>("StopProcess", async (sessionId, pid) =>
        {
            _executor.StopProcess(pid);
            var procs = _executor.ListProcesses();
            await _connection.InvokeAsync("DeliverProcessList", sessionId, procs, ct);
        });

        _connection.On<Guid>("ListServices", async (sessionId) =>
        {
            var svcs = _executor.ListServices();
            await _connection.InvokeAsync("DeliverServiceList", sessionId, svcs, ct);
        });

        _connection.On<Guid, string, string>("ControlService", async (sessionId, serviceName, action) =>
        {
            _executor.ControlService(serviceName, action);
            var svcs = _executor.ListServices();
            await _connection.InvokeAsync("DeliverServiceList", sessionId, svcs, ct);
        });

        _connection.On<Guid, string>("PowerAction", async (sessionId, action) =>
        {
            var args = action.Equals("restart", StringComparison.OrdinalIgnoreCase)
                ? "Restart-Computer -Force"
                : "Stop-Computer -Force";
            await _executor.ExecutePowerShellAsync(args, ct);
        });

        _connection.On<string, string, string>("UpdateAgent", async (version, downloadUrl, sha256) =>
        {
            try
            {
                _logger.LogInformation("Received remote update to v{Version} from {Url}.", version, downloadUrl);
                await AgentSelfUpdater.ApplyVerifiedUpdateAsync(downloadUrl, sha256, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Remote agent update failed.");
            }
        });

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _connection.StartAsync(ct);
                await _connection.InvokeAsync("RegisterAgent", state.DeviceId, cert.Thumbprint, ct);
                _logger.LogInformation("Connected to NEXUS Remote Support Relay for device {DeviceId}.", state.DeviceId);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Remote Support Relay connect failed; retrying in 15s.");
                await Task.Delay(TimeSpan.FromSeconds(15), ct);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }
}
