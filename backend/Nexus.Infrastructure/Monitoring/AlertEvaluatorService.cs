using Microsoft.EntityFrameworkCore;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Monitoring;

public sealed class AlertEvaluatorService
{
    private readonly NexusDbContext _db;

    public AlertEvaluatorService(NexusDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MonitoringAlert>> EvaluateMetricAsync(
        Device device,
        double cpuUsagePercent,
        double ramUsagePercent,
        IEnumerable<DeviceVolume> volumes,
        CancellationToken ct = default)
    {
        var triggered = new List<MonitoringAlert>();

        // CPU threshold
        if (cpuUsagePercent >= 90)
        {
            triggered.Add(await UpsertAlertAsync(device.Id, "CPU_HIGH", AlertSeverity.Critical,
                "Critical CPU Utilization", $"CPU usage at {cpuUsagePercent:F1}% (>= 90%)", ct));
        }
        else if (cpuUsagePercent >= 80)
        {
            triggered.Add(await UpsertAlertAsync(device.Id, "CPU_HIGH", AlertSeverity.Warning,
                "High CPU Utilization", $"CPU usage at {cpuUsagePercent:F1}% (>= 80%)", ct));
        }
        else
        {
            await ResolveIfActiveAsync(device.Id, "CPU_HIGH", ct);
        }

        // RAM threshold
        if (ramUsagePercent >= 95)
        {
            triggered.Add(await UpsertAlertAsync(device.Id, "RAM_HIGH", AlertSeverity.Critical,
                "Critical Memory Exhaustion", $"RAM usage at {ramUsagePercent:F1}% (>= 95%)", ct));
        }
        else if (ramUsagePercent >= 85)
        {
            triggered.Add(await UpsertAlertAsync(device.Id, "RAM_HIGH", AlertSeverity.Warning,
                "High Memory Utilization", $"RAM usage at {ramUsagePercent:F1}% (>= 85%)", ct));
        }
        else
        {
            await ResolveIfActiveAsync(device.Id, "RAM_HIGH", ct);
        }

        // Disk space thresholds (<5% Critical, <10% Warning, <20% Informational/Warning)
        var worstVolume = volumes.OrderBy(v => v.FreePercent).FirstOrDefault();
        if (worstVolume is not null)
        {
            if (worstVolume.FreePercent < 5.0)
            {
                triggered.Add(await UpsertAlertAsync(device.Id, "DISK_SPACE_LOW", AlertSeverity.Critical,
                    "Critical Disk Space", $"Drive {worstVolume.DriveLetter} has only {worstVolume.FreePercent:F1}% free", ct));
            }
            else if (worstVolume.FreePercent < 10.0)
            {
                triggered.Add(await UpsertAlertAsync(device.Id, "DISK_SPACE_LOW", AlertSeverity.Warning,
                    "Low Disk Space", $"Drive {worstVolume.DriveLetter} has {worstVolume.FreePercent:F1}% free", ct));
            }
            else if (worstVolume.FreePercent < 20.0)
            {
                triggered.Add(await UpsertAlertAsync(device.Id, "DISK_SPACE_LOW", AlertSeverity.Informational,
                    "Disk Space Below 20%", $"Drive {worstVolume.DriveLetter} has {worstVolume.FreePercent:F1}% free", ct));
            }
            else
            {
                await ResolveIfActiveAsync(device.Id, "DISK_SPACE_LOW", ct);
            }
        }

        // Update device overall status
        var activeAlerts = await _db.MonitoringAlerts
            .AsNoTracking()
            .Where(a => a.DeviceId == device.Id && (a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged))
            .Select(a => a.Severity)
            .ToListAsync(ct);

        if (activeAlerts.Contains(AlertSeverity.Critical))
            device.Status = DeviceStatus.Critical;
        else if (activeAlerts.Contains(AlertSeverity.Warning))
            device.Status = DeviceStatus.Warning;
        else
            device.Status = DeviceStatus.Online;

        return triggered;
    }

    public async Task<MonitoringAlert> UpsertAlertAsync(
        Guid deviceId,
        string ruleCode,
        AlertSeverity severity,
        string title,
        string message,
        CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var existing = await _db.MonitoringAlerts
            .FirstOrDefaultAsync(a =>
                a.DeviceId == deviceId &&
                a.RuleCode == ruleCode &&
                (a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged), ct);

        if (existing is not null)
        {
            existing.Severity = severity;
            existing.Title = title;
            existing.Message = message;
            existing.OccurrenceCount++;
            existing.LastTriggeredAt = now;
            return existing;
        }

        var created = new MonitoringAlert
        {
            DeviceId = deviceId,
            RuleCode = ruleCode,
            Severity = severity,
            Status = AlertStatus.Active,
            Title = title,
            Message = message,
            OccurrenceCount = 1,
            FirstTriggeredAt = now,
            LastTriggeredAt = now
        };
        _db.MonitoringAlerts.Add(created);
        return created;
    }

    public async Task ResolveIfActiveAsync(Guid deviceId, string ruleCode, CancellationToken ct = default)
    {
        var active = await _db.MonitoringAlerts
            .Where(a => a.DeviceId == deviceId &&
                        a.RuleCode == ruleCode &&
                        (a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged))
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        foreach (var alert in active)
        {
            alert.Status = AlertStatus.Resolved;
            alert.ResolvedAt = now;
        }
    }
}
