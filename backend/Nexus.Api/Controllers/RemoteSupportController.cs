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
[Route("api/v1/remote-sessions")]
[Authorize(Policy = NexusPolicies.RemoteSupport)]
public class RemoteSupportController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IAuditService _audit;

    public RemoteSupportController(NexusDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RemoteSessionDto>>> ListSessions(CancellationToken ct)
    {
        var items = await _db.RemoteSessions
            .AsNoTracking()
            .Include(s => s.Device)
            .Include(s => s.TechnicianUser)
            .OrderByDescending(s => s.StartedAt)
            .Take(100)
            .Select(s => new RemoteSessionDto(
                s.Id, s.DeviceId, s.Device.Hostname,
                s.TechnicianUserId, s.TechnicianUser.Username,
                s.Status, s.Reason, s.StartedAt, s.EndedAt))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost]
    public async Task<ActionResult<RemoteSessionDto>> StartSession([FromBody] StartRemoteSessionRequest request, CancellationToken ct)
    {
        var device = await _db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.DeviceId, ct);
        if (device is null) return NotFound(new { message = "Device not found." });

        var techId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var tech = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == techId, ct);

        var session = new RemoteSession
        {
            DeviceId = device.Id,
            TechnicianUserId = techId,
            Status = "Active",
            Reason = request.Reason,
            StartedAt = DateTimeOffset.UtcNow
        };

        _db.RemoteSessions.Add(session);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(techId, "REMOTE_SESSION_STARTED", "RemoteSession", session.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { device.Id, device.Hostname, request.Reason }, ct);

        return CreatedAtAction(nameof(ListSessions), new { id = session.Id }, new RemoteSessionDto(
            session.Id, session.DeviceId, device.Hostname, session.TechnicianUserId, tech.Username,
            session.Status, session.Reason, session.StartedAt, session.EndedAt));
    }

    [HttpPost("{id:guid}/end")]
    public async Task<IActionResult> EndSession(Guid id, CancellationToken ct)
    {
        var session = await _db.RemoteSessions.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (session is null) return NotFound();

        session.Status = "Ended";
        session.EndedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);

        var techId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(techId, "REMOTE_SESSION_ENDED", "RemoteSession", session.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), null, ct);

        return NoContent();
    }

    [HttpGet("{id:guid}/events")]
    public async Task<ActionResult<IReadOnlyList<RemoteSessionEventDto>>> ListEvents(Guid id, CancellationToken ct)
    {
        var events = await _db.RemoteSessionEvents
            .AsNoTracking()
            .Where(e => e.RemoteSessionId == id)
            .OrderByDescending(e => e.OccurredAt)
            .Select(e => new RemoteSessionEventDto(e.Id, e.RemoteSessionId, e.EventType, e.CommandOrTarget, e.OutputSummary, e.ExitCode, e.OccurredAt))
            .ToListAsync(ct);

        return Ok(events);
    }

    [HttpGet("{id:guid}/transfers")]
    public async Task<ActionResult<IReadOnlyList<RemoteFileTransferDto>>> ListTransfers(Guid id, CancellationToken ct)
    {
        var transfers = await _db.RemoteFileTransfers
            .AsNoTracking()
            .Where(t => t.RemoteSessionId == id)
            .OrderByDescending(t => t.TransferredAt)
            .Select(t => new RemoteFileTransferDto(t.Id, t.RemoteSessionId, t.Direction, t.FileName, t.FileSizeBytes, t.Sha256Hash, t.TransferredAt))
            .ToListAsync(ct);

        return Ok(transfers);
    }
}
