using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/system")]
[Authorize]
public class SystemController : ControllerBase
{
    private readonly NexusDbContext _db;

    public SystemController(NexusDbContext db)
    {
        _db = db;
    }

    [HttpGet("audit-logs")]
    [Authorize(Policy = NexusPolicies.ReadOnlyAudit)]
    public async Task<ActionResult<object>> ListAuditLogs(CancellationToken ct)
    {
        var logs = await _db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.OccurredAt)
            .Take(200)
            .ToListAsync(ct);
        return Ok(logs);
    }

    [HttpGet("settings")]
    [Authorize(Policy = NexusPolicies.ManageUsers)]
    public async Task<ActionResult<IReadOnlyList<ApplicationSetting>>> ListSettings(CancellationToken ct)
        => Ok(await _db.ApplicationSettings.AsNoTracking().OrderBy(s => s.Key).ToListAsync(ct));

    [HttpPost("settings")]
    [Authorize(Policy = NexusPolicies.ManageUsers)]
    public async Task<IActionResult> UpsertSetting([FromBody] UpsertSettingRequest request, CancellationToken ct)
    {
        var existing = await _db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == request.Key, ct);
        if (existing is null)
        {
            _db.ApplicationSettings.Add(new ApplicationSetting { Key = request.Key, Value = request.Value });
        }
        else
        {
            existing.Value = request.Value;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("backups")]
    [Authorize(Policy = NexusPolicies.ManageUsers)]
    public async Task<ActionResult<IReadOnlyList<BackupHistory>>> ListBackups(CancellationToken ct)
        => Ok(await _db.BackupHistories.AsNoTracking().OrderByDescending(b => b.CreatedAt).Take(50).ToListAsync(ct));
}
