using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Gateway;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/firewall")]
[Authorize]
public class FirewallController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly OpnsenseGatewayClient _gatewayClient;
    private readonly IAuditService _audit;
    private readonly IDataProtector _protector;

    public FirewallController(
        NexusDbContext db,
        OpnsenseGatewayClient gatewayClient,
        IAuditService audit,
        IDataProtectionProvider dataProtection)
    {
        _db = db;
        _gatewayClient = gatewayClient;
        _audit = audit;
        _protector = dataProtection.CreateProtector("Nexus.GatewaySecrets.v1");
    }

    [HttpGet("gateways")]
    public async Task<ActionResult<IReadOnlyList<FirewallGatewayDto>>> ListGateways(CancellationToken ct)
    {
        var items = await _db.FirewallDevices
            .AsNoTracking()
            .OrderBy(g => g.Name)
            .Select(g => new FirewallGatewayDto(g.Id, g.BranchId, g.Name, g.Platform, g.ManagementUrl, g.IsActive, g.LastSyncAt))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("gateways")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<ActionResult<FirewallGatewayDto>> RegisterGateway([FromBody] RegisterFirewallGatewayRequest request, CancellationToken ct)
    {
        var gw = new FirewallDevice
        {
            BranchId = request.BranchId,
            Name = request.Name.Trim(),
            Platform = request.Platform,
            ManagementUrl = request.ManagementUrl.Trim(),
            ApiKeyEncrypted = _protector.Protect(request.ApiKey),
            ApiSecretEncrypted = _protector.Protect(request.ApiSecret),
            VerifyTlsCertificate = request.VerifyTlsCertificate,
            IsActive = true
        };

        _db.FirewallDevices.Add(gw);
        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        await _audit.RecordAsync(actorId, "GATEWAY_REGISTERED", "FirewallDevice", gw.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { gw.Name, gw.Platform, gw.ManagementUrl }, ct);

        return CreatedAtAction(nameof(ListGateways), new { id = gw.Id },
            new FirewallGatewayDto(gw.Id, gw.BranchId, gw.Name, gw.Platform, gw.ManagementUrl, gw.IsActive, gw.LastSyncAt));
    }

    [HttpGet("policies")]
    public async Task<ActionResult<IReadOnlyList<FirewallPolicyDto>>> ListPolicies(CancellationToken ct)
    {
        var items = await _db.FirewallPolicies
            .AsNoTracking()
            .OrderBy(p => p.Priority)
            .Select(p => new FirewallPolicyDto(
                p.Id, p.FirewallDeviceId, p.Name, p.Description, p.Scope, p.RuleType,
                p.TargetJson, p.Action, p.Priority, p.IsEnabled, p.IsAppliedToGateway, p.LastAppliedAt))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("policies")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<ActionResult<FirewallPolicyDto>> CreatePolicy([FromBody] CreateFirewallPolicyRequest request, CancellationToken ct)
    {
        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var policy = new FirewallPolicy
        {
            FirewallDeviceId = request.FirewallDeviceId,
            Name = request.Name.Trim(),
            Description = request.Description,
            Scope = request.Scope,
            RuleType = request.RuleType,
            TargetJson = request.TargetJson,
            Action = request.Action,
            Priority = request.Priority,
            ScheduleWindow = request.ScheduleWindow,
            ExpiresAt = request.ExpiresAt,
            IsEnabled = true
        };

        _db.FirewallPolicies.Add(policy);
        _db.FirewallPolicyHistory.Add(new FirewallPolicyHistory
        {
            FirewallPolicyId = policy.Id,
            Version = 1,
            SnapshotJson = JsonSerializer.Serialize(new { policy.Name, policy.Scope, policy.RuleType, policy.TargetJson, policy.Action, policy.Priority, policy.IsEnabled }),
            ChangeAction = "CREATED",
            ChangedByUserId = actorId
        });

        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(ListPolicies), new { id = policy.Id }, new FirewallPolicyDto(
            policy.Id, policy.FirewallDeviceId, policy.Name, policy.Description, policy.Scope, policy.RuleType,
            policy.TargetJson, policy.Action, policy.Priority, policy.IsEnabled, policy.IsAppliedToGateway, policy.LastAppliedAt));
    }

    [HttpPost("policies/{id:guid}/apply")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<IActionResult> ApplyPolicy(Guid id, CancellationToken ct)
    {
        var policy = await _db.FirewallPolicies.Include(p => p.FirewallDevice).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (policy is null) return NotFound();

        var key = _protector.Unprotect(policy.FirewallDevice.ApiKeyEncrypted);
        var secret = _protector.Unprotect(policy.FirewallDevice.ApiSecretEncrypted);

        var result = await _gatewayClient.ApplyPolicySafelyAsync(policy.FirewallDevice, key, secret, policy, ct);
        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var nextVersion = await _db.FirewallPolicyHistory.CountAsync(h => h.FirewallPolicyId == policy.Id, ct) + 1;

        _db.FirewallPolicyHistory.Add(new FirewallPolicyHistory
        {
            FirewallPolicyId = policy.Id,
            Version = nextVersion,
            SnapshotJson = JsonSerializer.Serialize(new { policy.Name, policy.Action, policy.TargetJson, policy.IsEnabled, result.SavepointRevision }),
            ChangeAction = result.Success ? "APPLIED" : "FAILED_ROLLBACK",
            ChangedByUserId = actorId
        });

        if (result.Success)
        {
            policy.IsAppliedToGateway = true;
            policy.LastAppliedAt = DateTimeOffset.UtcNow;
            policy.FirewallDevice.LastSyncAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        return result.Success ? Ok(new { result.Message }) : StatusCode(StatusCodes.Status502BadGateway, new { result.Message });
    }

    [HttpPost("policies/{id:guid}/rollback")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<IActionResult> RollbackPolicy(Guid id, CancellationToken ct)
    {
        var policy = await _db.FirewallPolicies.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (policy is null) return NotFound();

        var previous = await _db.FirewallPolicyHistory
            .Where(h => h.FirewallPolicyId == id)
            .OrderByDescending(h => h.Version)
            .Skip(1)
            .FirstOrDefaultAsync(ct);

        if (previous is null)
        {
            return BadRequest(new { message = "No previous policy snapshot available for rollback." });
        }

        using var doc = JsonDocument.Parse(previous.SnapshotJson);
        if (doc.RootElement.TryGetProperty("Action", out var act)) policy.Action = act.GetString() ?? policy.Action;
        if (doc.RootElement.TryGetProperty("TargetJson", out var tgt)) policy.TargetJson = tgt.GetString() ?? policy.TargetJson;
        if (doc.RootElement.TryGetProperty("IsEnabled", out var en)) policy.IsEnabled = en.GetBoolean();
        policy.IsAppliedToGateway = false;

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var nextVersion = await _db.FirewallPolicyHistory.CountAsync(h => h.FirewallPolicyId == policy.Id, ct) + 1;
        _db.FirewallPolicyHistory.Add(new FirewallPolicyHistory
        {
            FirewallPolicyId = policy.Id,
            Version = nextVersion,
            SnapshotJson = previous.SnapshotJson,
            ChangeAction = "ROLLED_BACK",
            ChangedByUserId = actorId
        });

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(actorId, "FIREWALL_POLICY_ROLLED_BACK", "FirewallPolicy", policy.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { restoredVersion = previous.Version }, ct);

        return Ok(new { restoredVersion = previous.Version, policy.Action, policy.IsEnabled });
    }

    [HttpGet("blocked-domains")]
    public async Task<ActionResult<IReadOnlyList<BlockedDomainDto>>> ListBlockedDomains(CancellationToken ct)
    {
        var items = await _db.BlockedDomains
            .AsNoTracking()
            .OrderBy(d => d.Category)
            .ThenBy(d => d.DomainOrPattern)
            .Select(d => new BlockedDomainDto(d.Id, d.FirewallDeviceId, d.DomainOrPattern, d.Category, d.IsWhitelist, d.IsEnabled))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("blocked-domains")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<ActionResult<BlockedDomainDto>> AddBlockedDomain([FromBody] CreateBlockedDomainRequest request, CancellationToken ct)
    {
        var item = new BlockedDomain
        {
            FirewallDeviceId = request.FirewallDeviceId,
            DomainOrPattern = request.DomainOrPattern.Trim().ToLowerInvariant(),
            Category = request.Category,
            IsWhitelist = request.IsWhitelist,
            IsEnabled = true
        };
        _db.BlockedDomains.Add(item);
        await _db.SaveChangesAsync(ct);

        return Ok(new BlockedDomainDto(item.Id, item.FirewallDeviceId, item.DomainOrPattern, item.Category, item.IsWhitelist, item.IsEnabled));
    }
}
