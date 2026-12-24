using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Nexus.Api.Hubs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

public record AgentUpdateConfigRequest(string Version, string DownloadUrl, string Sha256);
public record AgentLatestVersionDto(string Version, string DownloadUrl, string Sha256);

[ApiController]
[Route("api/v1/agent")]
public class AgentUpdatesController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IHubContext<NexusRemoteHub> _remoteHub;
    private readonly IAuditService _audit;
    private readonly IWebHostEnvironment _env;

    public AgentUpdatesController(
        NexusDbContext db,
        IHubContext<NexusRemoteHub> remoteHub,
        IAuditService audit,
        IWebHostEnvironment env)
    {
        _db = db;
        _remoteHub = remoteHub;
        _audit = audit;
        _env = env;
    }

    [HttpGet("latest-version")]
    [AllowAnonymous]
    public async Task<ActionResult<AgentLatestVersionDto>> GetLatestVersion(CancellationToken ct)
    {
        var version = await GetSettingAsync("Agent:LatestVersion", ct) ?? "1.0.1";
        var url = await GetSettingAsync("Agent:DownloadUrl", ct);
        var sha = await GetSettingAsync("Agent:Sha256", ct);

        if (string.IsNullOrWhiteSpace(url))
        {
            var localZip = ResolveLocalPayloadPath();
            if (localZip is not null && System.IO.File.Exists(localZip))
            {
                url = $"{Request.Scheme}://{Request.Host}/api/v1/agent/download/agent-payload.zip";
                sha = await ComputeSha256Async(localZip, ct);
            }
        }

        return Ok(new AgentLatestVersionDto(version, url ?? string.Empty, sha ?? string.Empty));
    }

    [HttpGet("download/agent-payload.zip")]
    [AllowAnonymous]
    public IActionResult DownloadLocalPayload()
    {
        var localZip = ResolveLocalPayloadPath();
        if (localZip is null || !System.IO.File.Exists(localZip))
        {
            return NotFound(new { message = "agent-payload.zip not found on server." });
        }
        return PhysicalFile(localZip, "application/zip", "agent-payload.zip");
    }

    [HttpPost("configure-update")]
    [Authorize(Policy = NexusPolicies.ManageUsers)]
    public async Task<IActionResult> ConfigureUpdate([FromBody] AgentUpdateConfigRequest request, CancellationToken ct)
    {
        await UpsertSettingAsync("Agent:LatestVersion", request.Version.Trim(), ct);
        await UpsertSettingAsync("Agent:DownloadUrl", request.DownloadUrl.Trim(), ct);
        await UpsertSettingAsync("Agent:Sha256", request.Sha256.Trim().ToUpperInvariant(), ct);
        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(actorId, "AGENT_UPDATE_CONFIGURED", "ApplicationSetting", "Agent:LatestVersion",
            HttpContext.Connection.RemoteIpAddress?.ToString(), request, ct);

        return NoContent();
    }

    [HttpPost("~/api/v1/devices/{id:guid}/remote-update")]
    [Authorize(Policy = NexusPolicies.ManageAssets)]
    public async Task<IActionResult> TriggerRemoteUpdate(Guid id, CancellationToken ct)
    {
        var device = await _db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null) return NotFound();

        var latest = (await GetLatestVersion(ct)).Value;
        if (latest is null || string.IsNullOrWhiteSpace(latest.DownloadUrl) || string.IsNullOrWhiteSpace(latest.Sha256))
        {
            return BadRequest(new { message = "No update package or GitHub Release URL configured." });
        }

        await _remoteHub.Clients.Group($"agent:{device.Id}")
            .SendAsync("UpdateAgent", latest.Version, latest.DownloadUrl, latest.Sha256, ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(actorId, "AGENT_REMOTE_UPDATE_TRIGGERED", "Device", device.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), latest, ct);

        return Ok(new { triggered = true, device.Hostname, latest.Version, latest.DownloadUrl });
    }

    private async Task<string?> GetSettingAsync(string key, CancellationToken ct) =>
        await _db.ApplicationSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);

    private async Task UpsertSettingAsync(string key, string value, CancellationToken ct)
    {
        var existing = await _db.ApplicationSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (existing is null) _db.ApplicationSettings.Add(new ApplicationSetting { Key = key, Value = value });
        else { existing.Value = value; existing.UpdatedAt = DateTimeOffset.UtcNow; }
    }

    private string? ResolveLocalPayloadPath()
    {
        var candidates = new[]
        {
            Path.Combine(_env.ContentRootPath, "..", "..", "agent", "Nexus.Agent.Installer", "agent-payload.zip"),
            Path.Combine(AppContext.BaseDirectory, "agent-payload.zip")
        };
        return candidates.Select(Path.GetFullPath).FirstOrDefault(System.IO.File.Exists);
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken ct)
    {
        await using var stream = System.IO.File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexString(hash);
    }
}
