using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public class DashboardAndAlertsController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IAuditService _audit;

    public DashboardAndAlertsController(NexusDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet("dashboard/overview")]
    public async Task<ActionResult<DashboardOverviewDto>> GetOverview(CancellationToken ct)
    {
        var devices = await _db.Devices
            .AsNoTracking()
            .Select(d => new { d.Status })
            .ToListAsync(ct);

        var activeAlertsCount = await _db.MonitoringAlerts
            .AsNoTracking()
            .CountAsync(a => a.Status == AlertStatus.Active || a.Status == AlertStatus.Acknowledged, ct);

        var recentCutoff = DateTimeOffset.UtcNow.AddMinutes(-5);
        var recentMetrics = await _db.DeviceMetrics
            .AsNoTracking()
            .Where(m => m.RecordedAt >= recentCutoff)
            .Select(m => new { m.CpuUsagePercent, m.RamUsagePercent })
            .ToListAsync(ct);

        var avgCpu = recentMetrics.Count > 0 ? Math.Round(recentMetrics.Average(m => m.CpuUsagePercent), 1) : 0.0;
        var avgRam = recentMetrics.Count > 0 ? Math.Round(recentMetrics.Average(m => m.RamUsagePercent), 1) : 0.0;

        var recentAlerts = await _db.MonitoringAlerts
            .AsNoTracking()
            .Include(a => a.Device)
            .OrderByDescending(a => a.LastTriggeredAt)
            .Take(10)
            .Select(a => new AlertDto(
                a.Id, a.DeviceId, a.Device.Hostname, a.RuleCode,
                a.Severity, a.Status, a.Title, a.Message, a.OccurrenceCount,
                a.FirstTriggeredAt, a.LastTriggeredAt, a.AcknowledgedAt, a.ResolvedAt))
            .ToListAsync(ct);

        return Ok(new DashboardOverviewDto(
            devices.Count,
            devices.Count(d => d.Status == DeviceStatus.Online),
            devices.Count(d => d.Status == DeviceStatus.Offline),
            devices.Count(d => d.Status == DeviceStatus.Warning),
            devices.Count(d => d.Status == DeviceStatus.Critical),
            activeAlertsCount,
            avgCpu,
            avgRam,
            recentAlerts));
    }

    [HttpGet("alerts")]
    public async Task<ActionResult<IReadOnlyList<AlertDto>>> ListAlerts([FromQuery] AlertStatus? status, CancellationToken ct)
    {
        var query = _db.MonitoringAlerts.AsNoTracking().Include(a => a.Device).AsQueryable();
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);

        var alerts = await query
            .OrderByDescending(a => a.LastTriggeredAt)
            .Take(200)
            .Select(a => new AlertDto(
                a.Id, a.DeviceId, a.Device.Hostname, a.RuleCode,
                a.Severity, a.Status, a.Title, a.Message, a.OccurrenceCount,
                a.FirstTriggeredAt, a.LastTriggeredAt, a.AcknowledgedAt, a.ResolvedAt))
            .ToListAsync(ct);

        return Ok(alerts);
    }

    [HttpPost("alerts/{id:guid}/acknowledge")]
    [Authorize(Policy = NexusPolicies.AcknowledgeAlerts)]
    public async Task<IActionResult> AcknowledgeAlert(Guid id, CancellationToken ct)
    {
        var alert = await _db.MonitoringAlerts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (alert is null) return NotFound();

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        alert.Status = AlertStatus.Acknowledged;
        alert.AcknowledgedByUserId = actorId;
        alert.AcknowledgedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(actorId, "ALERT_ACKNOWLEDGED", "MonitoringAlert", alert.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), null, ct);

        return NoContent();
    }

    [HttpPost("alerts/{id:guid}/resolve")]
    [Authorize(Policy = NexusPolicies.AcknowledgeAlerts)]
    public async Task<IActionResult> ResolveAlert(Guid id, CancellationToken ct)
    {
        var alert = await _db.MonitoringAlerts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (alert is null) return NotFound();

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        alert.Status = AlertStatus.Resolved;
        alert.ResolvedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(actorId, "ALERT_RESOLVED", "MonitoringAlert", alert.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), null, ct);

        return NoContent();
    }
}
