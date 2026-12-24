using System.Runtime.Versioning;
using Nexus.Agent.Collectors;
using Nexus.Agent.Communication;
using Nexus.Agent.Security;

namespace Nexus.Agent.Service;

[SupportedOSPlatform("windows")]
public class Worker : BackgroundService
{
    private const string AgentVersion = "1.0.0";
    private readonly ILogger<Worker> _logger;
    private readonly AgentIdentityStore _identityStore;
    private readonly NexusApiClient _apiClient;
    private readonly RemoteSupportRelayClient _remoteRelay;
    private readonly WindowsHardwareCollector _hardwareCollector = new();
    private readonly WindowsStorageAndNetworkCollector _storageCollector = new();

    public Worker(
        ILogger<Worker> logger,
        AgentIdentityStore identityStore,
        NexusApiClient apiClient,
        RemoteSupportRelayClient remoteRelay)
    {
        _logger = logger;
        _identityStore = identityStore;
        _apiClient = apiClient;
        _remoteRelay = remoteRelay;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NEXUS Monitoring Agent starting (v{Version}).", AgentVersion);

        while (!_identityStore.IsEnrolled && !stoppingToken.IsCancellationRequested)
        {
            _logger.LogWarning("Agent is not enrolled yet. Waiting for enrollment...");
            await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        }

        if (stoppingToken.IsCancellationRequested) return;

        _ = Task.Run(() => _remoteRelay.ConnectAsync(stoppingToken), stoppingToken);
        using var perfCollector = new WindowsPerformanceCollector(_storageCollector);

        var nextHeartbeat = DateTimeOffset.UtcNow;
        var nextMetrics = DateTimeOffset.UtcNow.AddSeconds(5);
        var nextInventory = DateTimeOffset.UtcNow;

        while (!stoppingToken.IsCancellationRequested)
        {
            var state = _identityStore.LoadState();
            var hbInterval = TimeSpan.FromSeconds(state?.HeartbeatIntervalSeconds ?? 30);
            var metricInterval = TimeSpan.FromSeconds(state?.MetricsIntervalSeconds ?? 60);
            var invInterval = TimeSpan.FromHours(state?.InventoryIntervalHours ?? 24);
            var now = DateTimeOffset.UtcNow;

            if (now >= nextInventory)
            {
                await SendInventoryAsync(stoppingToken);
                nextInventory = now + invInterval;
            }

            if (now >= nextMetrics)
            {
                var sample = perfCollector.Sample();
                await _apiClient.SendOrBufferAsync("/api/v1/agent/metrics/batch", sample, sample.BatchId, stoppingToken);
                nextMetrics = now + metricInterval;
            }

            if (now >= nextHeartbeat)
            {
                var nics = _storageCollector.CollectNetworkInterfaces();
                var primaryIp = nics.FirstOrDefault(n => n.OperationalStatus == "Up" && !string.IsNullOrEmpty(n.IPv4Address))?.IPv4Address;
                var hb = new HeartbeatPayload(primaryIp, AgentVersion, Environment.TickCount64 / 1000, now);
                await _apiClient.SendOrBufferAsync("/api/v1/agent/heartbeat", hb, Guid.NewGuid(), stoppingToken);
                await _apiClient.FlushBufferAsync(stoppingToken);
                nextHeartbeat = now + hbInterval;
            }

            var backoff = _apiClient.GetNextBackoffDelay();
            await Task.Delay(backoff > TimeSpan.Zero ? backoff : TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task SendInventoryAsync(CancellationToken ct)
    {
        try
        {
            var hw = _hardwareCollector.Collect();
            var os = _storageCollector.CollectOs();
            var disks = _storageCollector.CollectDisks();
            var volumes = _storageCollector.CollectVolumes();
            var nics = _storageCollector.CollectNetworkInterfaces();
            var software = _storageCollector.CollectInstalledSoftware();

            var snapshot = new InventorySnapshot(
                Guid.NewGuid(),
                AgentVersion,
                hw,
                os,
                disks,
                volumes,
                nics,
                software,
                DateTimeOffset.UtcNow);

            await _apiClient.SendOrBufferAsync("/api/v1/agent/inventory", snapshot, snapshot.BatchId, ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to collect full inventory.");
        }
    }
}
