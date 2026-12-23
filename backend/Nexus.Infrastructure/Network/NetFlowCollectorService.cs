using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Monitoring;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Network;

/// <summary>
/// Listens on UDP (default 2055) for NetFlow v5 datagrams exported by OPNsense / routers
/// and aggregates real per-IP download/upload consumption in PostgreSQL.
/// </summary>
public sealed class NetFlowCollectorService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NetFlowCollectorService> _logger;
    private readonly int _udpPort;

    public NetFlowCollectorService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<NetFlowCollectorService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _udpPort = configuration.GetValue<int?>("Telemetry:NetFlowUdpPort") ?? 2055;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        UdpClient? udp = null;
        try
        {
            udp = new UdpClient(_udpPort);
            _logger.LogInformation("NetFlow v5 collector listening on UDP :{Port}", _udpPort);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not bind NetFlow UDP :{Port}; collector inactive.", _udpPort);
            return;
        }

        using (udp)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var result = await udp.ReceiveAsync(stoppingToken);
                    var flows = ParseNetFlowV5(result.Buffer);
                    if (flows.Count > 0)
                    {
                        await RecordFlowsAsync(flows, stoppingToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error processing NetFlow packet.");
                }
            }
        }
    }

    public static IReadOnlyList<(string SrcIp, string DstIp, long Octets)> ParseNetFlowV5(byte[] packet)
    {
        // NetFlow v5: 24-byte header + N * 48-byte flow records
        if (packet.Length < 24) return Array.Empty<(string, string, long)>();
        var version = BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(0, 2));
        if (version != 5) return Array.Empty<(string, string, long)>();

        var count = BinaryPrimitives.ReadUInt16BigEndian(packet.AsSpan(2, 2));
        var list = new List<(string, string, long)>(count);

        for (var i = 0; i < count; i++)
        {
            var offset = 24 + i * 48;
            if (offset + 48 > packet.Length) break;

            var srcIp = new IPAddress(packet.AsSpan(offset, 4)).ToString();
            var dstIp = new IPAddress(packet.AsSpan(offset + 4, 4)).ToString();
            var octets = BinaryPrimitives.ReadUInt32BigEndian(packet.AsSpan(offset + 20, 4));
            list.Add((srcIp, dstIp, octets));
        }

        return list;
    }

    private async Task RecordFlowsAsync(IReadOnlyList<(string SrcIp, string DstIp, long Octets)> flows, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var alerts = scope.ServiceProvider.GetRequiredService<AlertEvaluatorService>();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var defaultBranchId = await db.Branches.AsNoTracking().Select(b => b.Id).FirstOrDefaultAsync(ct);
        if (defaultBranchId == Guid.Empty) return;

        foreach (var (srcIp, dstIp, octets) in flows)
        {
            var localIp = IsPrivateIpv4(srcIp) ? srcIp : (IsPrivateIpv4(dstIp) ? dstIp : srcIp);
            var isUpload = localIp == srcIp;

            var device = await db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.PrimaryIpAddress == localIp, ct);
            var usage = await db.TrafficUsages.FirstOrDefaultAsync(u =>
                u.BranchId == defaultBranchId && u.SourceIp == localIp && u.UsageDate == today, ct);

            if (usage is null)
            {
                usage = new TrafficUsage
                {
                    BranchId = defaultBranchId,
                    DeviceId = device?.Id,
                    SourceIp = localIp,
                    UsageDate = today
                };
                db.TrafficUsages.Add(usage);
            }

            if (isUpload) usage.BytesUploaded += octets;
            else usage.BytesDownloaded += octets;
            usage.UpdatedAt = DateTimeOffset.UtcNow;

            if (device is not null)
            {
                var quota = await db.DeviceQuotas.AsNoTracking().FirstOrDefaultAsync(q => q.DeviceId == device.Id, ct);
                if (quota is not null && !quota.IsExempt && quota.DailyLimitBytes is > 0)
                {
                    var totalToday = usage.BytesDownloaded + usage.BytesUploaded;
                    var pct = (double)totalToday / quota.DailyLimitBytes.Value * 100.0;
                    if (pct >= 100)
                    {
                        await alerts.UpsertAlertAsync(device.Id, "QUOTA_EXCEEDED", AlertSeverity.Critical,
                            "Daily Bandwidth Quota Exceeded", $"{device.Hostname} exceeded daily quota ({pct:F0}%).", ct);
                    }
                    else if (pct >= quota.WarningThresholdPercent)
                    {
                        await alerts.UpsertAlertAsync(device.Id, "QUOTA_WARNING", AlertSeverity.Warning,
                            "Bandwidth Quota Warning", $"{device.Hostname} reached {pct:F0}% of daily quota.", ct);
                    }
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static bool IsPrivateIpv4(string ip) =>
        ip.StartsWith("10.") || ip.StartsWith("192.168.") || ip.StartsWith("172.16.");
}
