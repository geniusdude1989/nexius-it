using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/agent")]
public class AgentEnrollmentController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly ITokenService _tokenService;
    private readonly ICertificateAuthorityService _ca;
    private readonly IAuditService _audit;

    public AgentEnrollmentController(
        NexusDbContext db,
        ITokenService tokenService,
        ICertificateAuthorityService ca,
        IAuditService audit)
    {
        _db = db;
        _tokenService = tokenService;
        _ca = ca;
        _audit = audit;
    }

    [HttpPost("enroll-tokens")]
    [Authorize(Policy = NexusPolicies.ManageAssets)]
    public async Task<ActionResult<CreateEnrollmentTokenResponse>> CreateEnrollmentToken(
        [FromBody] CreateEnrollmentTokenRequest request,
        CancellationToken ct)
    {
        var branchExists = await _db.Branches.AnyAsync(b => b.Id == request.BranchId, ct);
        if (!branchExists)
        {
            return BadRequest(new { message = "Branch does not exist." });
        }

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : Guid.Empty;
        var rawToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var tokenHash = _tokenService.HashToken(rawToken);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(Math.Clamp(request.ExpiresInHours, 1, 720));

        var entity = new EnrollmentToken
        {
            BranchId = request.BranchId,
            CreatedByUserId = actorId,
            TokenHash = tokenHash,
            Description = request.Description,
            MaxUses = Math.Max(1, request.MaxUses),
            ExpiresAt = expiresAt
        };

        _db.EnrollmentTokens.Add(entity);
        await _db.SaveChangesAsync(ct);

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(actorId, "ENROLL_TOKEN_CREATED", "EnrollmentToken", entity.Id.ToString(), ip,
            new { entity.BranchId, entity.MaxUses, entity.ExpiresAt }, ct);

        return Ok(new CreateEnrollmentTokenResponse(entity.Id, rawToken, entity.BranchId, entity.MaxUses, entity.ExpiresAt));
    }

    [HttpPost("enroll")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<ActionResult<AgentEnrollResponse>> Enroll([FromBody] AgentEnrollRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.HardwareFingerprintHash))
        {
            return BadRequest(new { message = "HardwareFingerprintHash is required." });
        }

        var tokenHash = _tokenService.HashToken(request.EnrollmentToken.Trim());
        var token = await _db.EnrollmentTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

        if (token is null || token.ExpiresAt <= DateTimeOffset.UtcNow || token.UsesCount >= token.MaxUses)
        {
            return Unauthorized(new { message = "Invalid, expired, or exhausted enrollment token." });
        }

        var now = DateTimeOffset.UtcNow;
        var device = await _db.Devices
            .FirstOrDefaultAsync(d => d.HardwareFingerprintHash == request.HardwareFingerprintHash, ct);

        if (device is null)
        {
            device = new Device
            {
                BranchId = token.BranchId,
                HardwareFingerprintHash = request.HardwareFingerprintHash,
                Hostname = request.Hostname.Trim(),
                PrimaryIpAddress = request.PrimaryIpAddress,
                PrimaryMacAddress = request.PrimaryMacAddress,
                AgentVersion = request.AgentVersion,
                IsAgentManaged = true,
                Category = DeviceCategory.Desktop,
                Status = DeviceStatus.Online,
                LastHeartbeatAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.Devices.Add(device);
            _db.DeviceHistory.Add(new DeviceHistory
            {
                DeviceId = device.Id,
                EventType = "DEVICE_ENROLLED",
                NewValue = device.Hostname,
                Description = $"Enrolled via token {token.Id}",
                RecordedAt = now
            });
        }
        else
        {
            if (device.Hostname != request.Hostname.Trim())
            {
                _db.DeviceHistory.Add(new DeviceHistory
                {
                    DeviceId = device.Id,
                    EventType = "HOSTNAME_CHANGED",
                    OldValue = device.Hostname,
                    NewValue = request.Hostname.Trim(),
                    RecordedAt = now
                });
                device.Hostname = request.Hostname.Trim();
            }

            if (device.PrimaryIpAddress != request.PrimaryIpAddress)
            {
                _db.DeviceHistory.Add(new DeviceHistory
                {
                    DeviceId = device.Id,
                    EventType = "IP_CHANGED",
                    OldValue = device.PrimaryIpAddress,
                    NewValue = request.PrimaryIpAddress,
                    RecordedAt = now
                });
                device.PrimaryIpAddress = request.PrimaryIpAddress;
            }

            device.PrimaryMacAddress = request.PrimaryMacAddress ?? device.PrimaryMacAddress;
            device.AgentVersion = request.AgentVersion ?? device.AgentVersion;
            device.IsAgentManaged = true;
            device.Status = DeviceStatus.Online;
            device.LastHeartbeatAt = now;
            device.UpdatedAt = now;
        }

        var (signedCert, certPem) = _ca.SignDeviceCsr(request.CsrPem, device.Id, TimeSpan.FromDays(365));
        using (signedCert)
        {
            _db.DeviceCertificates.Add(new DeviceCertificate
            {
                DeviceId = device.Id,
                Thumbprint = signedCert.Thumbprint,
                SerialNumber = signedCert.SerialNumber,
                PublicKeyPem = signedCert.GetECDsaPublicKey()?.ExportSubjectPublicKeyInfoPem(),
                IssuedAt = now,
                ExpiresAt = signedCert.NotAfter.ToUniversalTime(),
                IsRevoked = false
            });
        }

        token.UsesCount++;
        await _db.SaveChangesAsync(ct);

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(null, "DEVICE_ENROLLED", "Device", device.Id.ToString(), ip,
            new { device.Hostname, device.PrimaryIpAddress }, ct);

        return Ok(new AgentEnrollResponse(
            device.Id,
            certPem,
            _ca.GetCaCertificatePem(),
            DateTimeOffset.UtcNow.AddDays(365),
            new AgentPolicyDto(30, 60, 24)));
    }
}
