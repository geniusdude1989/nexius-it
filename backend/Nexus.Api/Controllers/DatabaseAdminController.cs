using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Nexus.Api.Hubs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Database;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

public record PhenixDiagnoseRequest(string TargetHost, int Port = 1433, string Engine = "SQL Server");
public record PhenixClientRepairRequest(Guid DeviceId, string DbServerHost, int Port = 1433, string Engine = "SQL Server");

[ApiController]
[Route("api/v1/db-admin")]
[Authorize(Policy = NexusPolicies.ManageUsers)]
public class DatabaseAdminController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly DatabaseAdminService _dbAdmin;
    private readonly IHubContext<NexusRemoteHub> _remoteHub;
    private readonly IAuditService _audit;

    public DatabaseAdminController(
        NexusDbContext db,
        DatabaseAdminService dbAdmin,
        IHubContext<NexusRemoteHub> remoteHub,
        IAuditService audit)
    {
        _db = db;
        _dbAdmin = dbAdmin;
        _remoteHub = remoteHub;
        _audit = audit;
    }

    [HttpGet("status")]
    public async Task<ActionResult<DbHealthStatusDto>> GetStatus(CancellationToken ct)
        => Ok(await _dbAdmin.GetHealthStatusAsync(ct));

    [HttpPost("backup")]
    public async Task<ActionResult<BackupHistory>> RunBackup(CancellationToken ct)
    {
        var result = await _dbAdmin.RunSafeBackupAsync(ct);
        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(actorId, "DB_SAFE_BACKUP", "BackupHistory", result.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { result.Status, result.FileSizeBytes }, ct);
        return Ok(result);
    }

    [HttpPost("safe-repair")]
    public async Task<ActionResult<object>> RunSafeRepair(CancellationToken ct)
    {
        var (backup, summary) = await _dbAdmin.RunNonBlockingSafeRepairAsync(ct);
        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(actorId, "DB_SAFE_REPAIR", "Database", "nexus_it",
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { backupId = backup.Id, summary }, ct);

        return Ok(new { backup, summary });
    }

    [HttpPost("phenix-diagnose")]
    public async Task<ActionResult<PhenixDiagnosticResultDto>> DiagnosePhenix(
        [FromBody] PhenixDiagnoseRequest request,
        CancellationToken ct)
        => Ok(await _dbAdmin.DiagnosePhenixDatabaseAsync(request.TargetHost.Trim(), request.Port, request.Engine, ct));

    [HttpPost("phenix-repair-client")]
    public async Task<ActionResult<object>> RepairPhenixClient(
        [FromBody] PhenixClientRepairRequest request,
        CancellationToken ct)
    {
        var device = await _db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == request.DeviceId, ct);
        if (device is null) return NotFound(new { message = "Target device not found." });

        var techId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var session = new RemoteSession
        {
            DeviceId = device.Id,
            TechnicianUserId = techId,
            Status = "Active",
            Reason = $"Phenix ERP DB Connectivity Safe Repair ({request.DbServerHost}:{request.Port})",
            StartedAt = DateTimeOffset.UtcNow
        };
        _db.RemoteSessions.Add(session);

        // Safe, non-destructive PowerShell repair: flush DNS, ensure firewall allows DB port, start DB browser/engine if present, test TCP
        var safeHost = request.DbServerHost.Trim().Replace("'", "");
        var script =
            $"Clear-DnsClientCache; " +
            $"if (-not (Get-NetFirewallRule -DisplayName 'NEXUS-Phenix-DB-{request.Port}' -ErrorAction SilentlyContinue)) {{ " +
            $"New-NetFirewallRule -DisplayName 'NEXUS-Phenix-DB-{request.Port}' -Direction Outbound -Protocol TCP -RemotePort {request.Port} -Action Allow | Out-Null; " +
            $"New-NetFirewallRule -DisplayName 'NEXUS-Phenix-DB-In-{request.Port}' -Direction Inbound -Protocol TCP -LocalPort {request.Port} -Action Allow | Out-Null }}; " +
            $"Get-Service -Name 'SQLBrowser','MSSQL*','postgresql*' -ErrorAction SilentlyContinue | Where-Object {{ $_.Status -ne 'Running' -and $_.StartType -ne 'Disabled' }} | Start-Service -ErrorAction SilentlyContinue; " +
            $"Test-NetConnection -ComputerName '{safeHost}' -Port {request.Port} | Select-Object ComputerName, RemotePort, TcpTestSucceeded | Format-List";

        _db.RemoteSessionEvents.Add(new RemoteSessionEvent
        {
            RemoteSessionId = session.Id,
            EventType = "PHENIX_DB_REPAIR",
            CommandOrTarget = script,
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        await _remoteHub.Clients.Group($"agent:{device.Id}").SendAsync("ExecuteCommand", session.Id, script, ct);
        await _audit.RecordAsync(techId, "PHENIX_CLIENT_REPAIR_DISPATCHED", "Device", device.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { request.DbServerHost, request.Port }, ct);

        return Ok(new { sessionId = session.Id, dispatched = true, targetDevice = device.Hostname });
    }
}
