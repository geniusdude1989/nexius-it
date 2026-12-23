using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/bandwidth")]
[Authorize]
public class BandwidthController : ControllerBase
{
    private readonly NexusDbContext _db;

    public BandwidthController(NexusDbContext db)
    {
        _db = db;
    }

    [HttpGet("summary")]
    public async Task<ActionResult<BandwidthSummaryDto>> GetSummary(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        var monthRows = await _db.TrafficUsages
            .AsNoTracking()
            .Where(u => u.UsageDate >= monthStart)
            .ToListAsync(ct);

        var todayRows = monthRows.Where(u => u.UsageDate == today).ToList();
        var devices = await _db.Devices.AsNoTracking().ToDictionaryAsync(d => d.Id, d => d.Hostname, ct);
        var quotas = await _db.DeviceQuotas.AsNoTracking().ToDictionaryAsync(q => q.DeviceId, ct);

        var top = monthRows
            .GroupBy(u => new { u.DeviceId, u.SourceIp })
            .Select(g =>
            {
                var dl = g.Sum(x => x.BytesDownloaded);
                var ul = g.Sum(x => x.BytesUploaded);
                var total = dl + ul;
                DeviceQuota? q = g.Key.DeviceId.HasValue && quotas.TryGetValue(g.Key.DeviceId.Value, out var found) ? found : null;
                var pct = q?.MonthlyLimitBytes is > 0 ? Math.Round((double)total / q.MonthlyLimitBytes.Value * 100.0, 1) : (double?)null;
                var hostname = g.Key.DeviceId.HasValue && devices.TryGetValue(g.Key.DeviceId.Value, out var h) ? h : g.Key.SourceIp;

                return new BandwidthConsumerDto(
                    g.Key.DeviceId, hostname, g.Key.SourceIp, dl, ul, total,
                    q?.MonthlyLimitBytes, pct, q?.IsExempt ?? false);
            })
            .OrderByDescending(c => c.TotalBytes)
            .Take(25)
            .ToList();

        return Ok(new BandwidthSummaryDto(
            todayRows.Sum(r => r.BytesDownloaded),
            todayRows.Sum(r => r.BytesUploaded),
            monthRows.Sum(r => r.BytesDownloaded),
            monthRows.Sum(r => r.BytesUploaded),
            top));
    }

    [HttpPost("quotas")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<IActionResult> UpsertQuota([FromBody] UpsertDeviceQuotaRequest request, CancellationToken ct)
    {
        var quota = await _db.DeviceQuotas.FirstOrDefaultAsync(q => q.DeviceId == request.DeviceId, ct);
        if (quota is null)
        {
            quota = new DeviceQuota { DeviceId = request.DeviceId };
            _db.DeviceQuotas.Add(quota);
        }

        quota.DailyLimitBytes = request.DailyLimitBytes;
        quota.MonthlyLimitBytes = request.MonthlyLimitBytes;
        quota.SpeedLimitKbps = request.SpeedLimitKbps;
        quota.WarningThresholdPercent = request.WarningThresholdPercent;
        quota.CriticalThresholdPercent = request.CriticalThresholdPercent;
        quota.ExceededAction = request.ExceededAction;
        quota.IsExempt = request.IsExempt;
        quota.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
