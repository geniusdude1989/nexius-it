using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Monitoring;

public sealed class OfflineDetectionService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OfflineDetectionService> _logger;

    public OfflineDetectionService(IServiceScopeFactory scopeFactory, ILogger<OfflineDetectionService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckOfflineDevicesAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error in OfflineDetectionService.");
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }

    private async Task CheckOfflineDevicesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var alerts = scope.ServiceProvider.GetRequiredService<AlertEvaluatorService>();

        var cutoff = DateTimeOffset.UtcNow.AddSeconds(-90);
        var staleDevices = await db.Devices
            .Where(d => d.IsAgentManaged &&
                        d.Status != DeviceStatus.Offline &&
                        d.Status != DeviceStatus.Retired &&
                        (d.LastHeartbeatAt == null || d.LastHeartbeatAt < cutoff))
            .ToListAsync(ct);

        if (staleDevices.Count == 0) return;

        foreach (var device in staleDevices)
        {
            device.Status = DeviceStatus.Offline;
            await alerts.UpsertAlertAsync(
                device.Id,
                "DEVICE_OFFLINE",
                AlertSeverity.Critical,
                "Device Offline",
                $"No heartbeat received from {device.Hostname} since {device.LastHeartbeatAt:u}.",
                ct);
        }

        await db.SaveChangesAsync(ct);
    }
}
