using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public class IncidentsAndMaintenanceController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IAuditService _audit;

    public IncidentsAndMaintenanceController(NexusDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet("incidents")]
    public async Task<ActionResult<IReadOnlyList<IncidentDto>>> ListIncidents(CancellationToken ct)
    {
        var items = await _db.Incidents
            .AsNoTracking()
            .Include(i => i.Device)
            .OrderByDescending(i => i.CreatedAt)
            .Select(i => new IncidentDto(
                i.Id, i.DeviceId, i.Device != null ? i.Device.Hostname : null,
                i.Title, i.Description, i.Severity, i.Status, i.ResolutionNotes, i.CreatedAt, i.ResolvedAt))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("incidents")]
    [Authorize(Policy = NexusPolicies.AcknowledgeAlerts)]
    public async Task<ActionResult<IncidentDto>> CreateIncident([FromBody] CreateIncidentRequest request, CancellationToken ct)
    {
        var incident = new Incident
        {
            DeviceId = request.DeviceId,
            AlertId = request.AlertId,
            Title = request.Title.Trim(),
            Description = request.Description,
            Severity = request.Severity,
            Status = "Open"
        };
        _db.Incidents.Add(incident);
        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(actorId, "INCIDENT_CREATED", "Incident", incident.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { incident.Title }, ct);

        return CreatedAtAction(nameof(ListIncidents), new { id = incident.Id }, new IncidentDto(
            incident.Id, incident.DeviceId, null, incident.Title, incident.Description,
            incident.Severity, incident.Status, incident.ResolutionNotes, incident.CreatedAt, incident.ResolvedAt));
    }

    [HttpPost("incidents/{id:guid}/resolve")]
    [Authorize(Policy = NexusPolicies.AcknowledgeAlerts)]
    public async Task<IActionResult> ResolveIncident(Guid id, [FromBody] ResolveIncidentRequest request, CancellationToken ct)
    {
        var inc = await _db.Incidents.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inc is null) return NotFound();

        inc.Status = "Resolved";
        inc.ResolutionNotes = request.ResolutionNotes;
        inc.ResolvedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("maintenance")]
    public async Task<ActionResult<IReadOnlyList<MaintenanceDto>>> ListMaintenance(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var items = await _db.DeviceMaintenances
            .AsNoTracking()
            .Include(m => m.Device)
            .OrderByDescending(m => m.ScheduledFor)
            .Select(m => new MaintenanceDto(
                m.Id, m.DeviceId, m.Device.Hostname, m.MaintenanceType,
                m.Title, m.Notes, m.Status, m.ScheduledFor, m.CompletedAt,
                m.Status != "Completed" && m.ScheduledFor < now))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("maintenance")]
    [Authorize(Policy = NexusPolicies.ManageAssets)]
    public async Task<ActionResult<MaintenanceDto>> CreateMaintenance([FromBody] CreateMaintenanceRequest request, CancellationToken ct)
    {
        var device = await _db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.DeviceId, ct);
        if (device is null) return NotFound(new { message = "Device not found." });

        var techId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var m = new DeviceMaintenance
        {
            DeviceId = device.Id,
            MaintenanceType = request.MaintenanceType,
            Title = request.Title.Trim(),
            Notes = request.Notes,
            Status = "Scheduled",
            TechnicianUserId = techId,
            ScheduledFor = request.ScheduledFor
        };
        _db.DeviceMaintenances.Add(m);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(ListMaintenance), new { id = m.Id }, new MaintenanceDto(
            m.Id, m.DeviceId, device.Hostname, m.MaintenanceType, m.Title, m.Notes,
            m.Status, m.ScheduledFor, m.CompletedAt, false));
    }

    [HttpPost("maintenance/{id:guid}/complete")]
    [Authorize(Policy = NexusPolicies.ManageAssets)]
    public async Task<IActionResult> CompleteMaintenance(Guid id, CancellationToken ct)
    {
        var m = await _db.DeviceMaintenances.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (m is null) return NotFound();

        m.Status = "Completed";
        m.CompletedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
