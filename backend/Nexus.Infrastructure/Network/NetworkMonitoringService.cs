using System.Net.NetworkInformation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Monitoring;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Network;

public sealed class NetworkMonitoringService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NetworkMonitoringService> _logger;

    public NetworkMonitoringService(IServiceScopeFactory scopeFactory, ILogger<NetworkMonitoringService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProbeRegisteredNetworkDevicesAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Error in NetworkMonitoringService.");
            }

            await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
        }
    }

    private async Task ProbeRegisteredNetworkDevicesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var alerts = scope.ServiceProvider.GetRequiredService<AlertEvaluatorService>();

        var devices = await db.NetworkDevices.ToListAsync(ct);
        if (devices.Count == 0) return;

        var now = DateTimeOffset.UtcNow;
        foreach (var dev in devices)
        {
            var (avgMs, lossPct) = await MeasurePingAsync(dev.IpAddress, 3);
            dev.ResponseTimeMs = avgMs;
            dev.PacketLossPercent = lossPct;
            dev.Status = lossPct >= 100 ? DeviceStatus.Offline : (lossPct > 20 || avgMs > 150 ? DeviceStatus.Warning : DeviceStatus.Online);
            if (lossPct < 100) dev.LastSeenAt = now;

            db.NetworkMetrics.Add(new NetworkMetric
            {
                NetworkDeviceId = dev.Id,
                LatencyMs = avgMs,
                PacketLossPercent = lossPct,
                IsReachable = lossPct < 100,
                RecordedAt = now
            });

            if (dev.LinkedDeviceId.HasValue && lossPct > 25 && lossPct < 100)
            {
                await alerts.UpsertAlertAsync(dev.LinkedDeviceId.Value, "NETWORK_PACKET_LOSS", AlertSeverity.Warning,
                    "High Packet Loss", $"{dev.IpAddress} experiencing {lossPct:F0}% packet loss.", ct);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task<(double AvgMs, double LossPct)> MeasurePingAsync(string ip, int count)
    {
        var rtts = new List<long>();
        var failed = 0;

        for (var i = 0; i < count; i++)
        {
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(ip, 800);
                if (reply.Status == IPStatus.Success) rtts.Add(reply.RoundtripTime);
                else failed++;
            }
            catch
            {
                failed++;
            }
        }

        var avg = rtts.Count > 0 ? Math.Round(rtts.Average(), 2) : 0;
        var loss = Math.Round((double)failed / count * 100.0, 1);
        return (avg, loss);
    }
}
