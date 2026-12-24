using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Hubs;

public sealed class NexusRemoteHub : Hub
{
    private readonly NexusDbContext _db;

    public NexusRemoteHub(NexusDbContext db)
    {
        _db = db;
    }

    public async Task<bool> RegisterAgent(Guid deviceId, string thumbprint)
    {
        var now = DateTimeOffset.UtcNow;
        var valid = await _db.DeviceCertificates
            .AsNoTracking()
            .AnyAsync(c => c.DeviceId == deviceId && c.Thumbprint == thumbprint && !c.IsRevoked && c.ExpiresAt > now);

        if (!valid)
        {
            Context.Abort();
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"agent:{deviceId}");
        return true;
    }

    public async Task<bool> RegisterDesktopHelper(Guid deviceId, string thumbprint)
    {
        var now = DateTimeOffset.UtcNow;
        var valid = await _db.DeviceCertificates
            .AsNoTracking()
            .AnyAsync(c => c.DeviceId == deviceId && c.Thumbprint == thumbprint && !c.IsRevoked && c.ExpiresAt > now);

        if (!valid)
        {
            Context.Abort();
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"desktop:{deviceId}");
        return true;
    }

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task JoinSession(Guid sessionId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"session:{sessionId}");
    }

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task SendCommand(Guid sessionId, Guid deviceId, string command)
    {
        _db.RemoteSessionEvents.Add(new RemoteSessionEvent
        {
            RemoteSessionId = sessionId,
            EventType = "POWERSHELL",
            CommandOrTarget = command,
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        await Clients.Group($"agent:{deviceId}").SendAsync("ExecuteCommand", sessionId, command);
    }

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task RequestProcesses(Guid sessionId, Guid deviceId)
        => await Clients.Group($"agent:{deviceId}").SendAsync("ListProcesses", sessionId);

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task StopProcess(Guid sessionId, Guid deviceId, int pid, string processName)
    {
        _db.RemoteSessionEvents.Add(new RemoteSessionEvent
        {
            RemoteSessionId = sessionId,
            EventType = "PROCESS_STOP",
            CommandOrTarget = $"{processName} (PID {pid})",
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        await Clients.Group($"agent:{deviceId}").SendAsync("StopProcess", sessionId, pid);
    }

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task RequestServices(Guid sessionId, Guid deviceId)
        => await Clients.Group($"agent:{deviceId}").SendAsync("ListServices", sessionId);

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task ControlService(Guid sessionId, Guid deviceId, string serviceName, string action)
    {
        _db.RemoteSessionEvents.Add(new RemoteSessionEvent
        {
            RemoteSessionId = sessionId,
            EventType = "SERVICE_CTRL",
            CommandOrTarget = $"{action} {serviceName}",
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        await Clients.Group($"agent:{deviceId}").SendAsync("ControlService", sessionId, serviceName, action);
    }

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task RequestScreenFrame(Guid sessionId, Guid deviceId)
        => await Clients.Group($"desktop:{deviceId}").SendAsync("CaptureScreen", sessionId);

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task SendMouseClick(Guid sessionId, Guid deviceId, double xNorm, double yNorm, string button)
        => await Clients.Group($"desktop:{deviceId}").SendAsync("MouseClick", xNorm, yNorm, button);

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task SendKeyText(Guid sessionId, Guid deviceId, string text)
        => await Clients.Group($"desktop:{deviceId}").SendAsync("KeyText", text);

    [Authorize(Policy = NexusPolicies.RemoteSupport)]
    public async Task SendPowerAction(Guid sessionId, Guid deviceId, string action)
    {
        _db.RemoteSessionEvents.Add(new RemoteSessionEvent
        {
            RemoteSessionId = sessionId,
            EventType = $"POWER_{action.ToUpperInvariant()}",
            CommandOrTarget = action,
            OccurredAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        await Clients.Group($"agent:{deviceId}").SendAsync("PowerAction", sessionId, action);
    }

    public async Task DeliverCommandResult(Guid sessionId, string stdout, string stderr, int exitCode)
    {
        var summary = string.IsNullOrWhiteSpace(stderr) ? stdout : $"{stdout}\n[STDERR]\n{stderr}";
        if (summary.Length > 2000) summary = summary[..2000];

        var lastCmd = await _db.RemoteSessionEvents
            .Where(e => e.RemoteSessionId == sessionId && e.EventType == "POWERSHELL" && e.ExitCode == null)
            .OrderByDescending(e => e.OccurredAt)
            .FirstOrDefaultAsync();

        if (lastCmd is not null)
        {
            lastCmd.OutputSummary = summary;
            lastCmd.ExitCode = exitCode;
            await _db.SaveChangesAsync();
        }

        await Clients.Group($"session:{sessionId}").SendAsync("CommandResult", new { stdout, stderr, exitCode });
    }

    public async Task DeliverProcessList(Guid sessionId, object processes)
        => await Clients.Group($"session:{sessionId}").SendAsync("ProcessList", processes);

    public async Task DeliverServiceList(Guid sessionId, object services)
        => await Clients.Group($"session:{sessionId}").SendAsync("ServiceList", services);

    public async Task DeliverScreenFrame(Guid sessionId, string base64Jpeg, int width, int height)
        => await Clients.Group($"session:{sessionId}").SendAsync("ScreenFrame", new { image = base64Jpeg, width, height });
}
