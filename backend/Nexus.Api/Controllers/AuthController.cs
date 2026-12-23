using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;
using Nexus.Infrastructure.Security;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IMfaService _mfaService;
    private readonly IAuditService _audit;
    private readonly IDataProtector _mfaProtector;
    private readonly JwtOptions _jwtOptions;

    public AuthController(
        NexusDbContext db,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IMfaService mfaService,
        IAuditService audit,
        IDataProtectionProvider dataProtection,
        IOptions<JwtOptions> jwtOptions)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _mfaService = mfaService;
        _audit = audit;
        _mfaProtector = dataProtection.CreateProtector("Nexus.MfaSecrets.v1");
        _jwtOptions = jwtOptions.Value;
    }

    [HttpPost("login")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Username == request.Username, ct);

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        if (user is null || !user.IsActive)
        {
            await _audit.RecordAsync(null, "AUTH_LOGIN_FAILED", "User", request.Username, ip, new { reason = "unknown_or_inactive" }, ct);
            return Unauthorized(new { message = "Invalid credentials." });
        }

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc > DateTimeOffset.UtcNow)
        {
            await _audit.RecordAsync(user.Id, "AUTH_LOGIN_LOCKED", "User", user.Id.ToString(), ip, null, ct);
            return StatusCode(StatusCodes.Status423Locked, new { message = "Account is temporarily locked due to failed attempts." });
        }

        if (!_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= 5)
            {
                user.LockoutEndUtc = DateTimeOffset.UtcNow.AddMinutes(15);
            }
            await _db.SaveChangesAsync(ct);
            await _audit.RecordAsync(user.Id, "AUTH_LOGIN_FAILED", "User", user.Id.ToString(), ip, new { attempts = user.FailedLoginAttempts }, ct);
            return Unauthorized(new { message = "Invalid credentials." });
        }

        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;

        if (user.MfaEnabled)
        {
            await _db.SaveChangesAsync(ct);
            var challenge = _tokenService.GenerateMfaChallengeToken(user.Id);
            return Ok(new LoginResponse(true, challenge, null, null, null, null));
        }

        return Ok(await IssueSessionAsync(user, ip, ct));
    }

    [HttpPost("mfa/verify")]
    [EnableRateLimiting("auth")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> VerifyMfa([FromBody] MfaVerifyRequest request, CancellationToken ct)
    {
        var userId = _tokenService.ValidateMfaChallengeToken(request.MfaChallengeToken);
        if (userId is null)
        {
            return Unauthorized(new { message = "Invalid or expired MFA challenge." });
        }

        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == userId.Value && u.IsActive, ct);

        if (user is null || string.IsNullOrEmpty(user.MfaSecretEncrypted))
        {
            return Unauthorized(new { message = "MFA is not configured for this account." });
        }

        var secret = _mfaProtector.Unprotect(user.MfaSecretEncrypted);
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        if (!_mfaService.VerifyTotp(secret, request.Code))
        {
            await _audit.RecordAsync(user.Id, "AUTH_MFA_FAILED", "User", user.Id.ToString(), ip, null, ct);
            return Unauthorized(new { message = "Invalid MFA verification code." });
        }

        return Ok(await IssueSessionAsync(user, ip, ct));
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    public async Task<ActionResult<MfaSetupResponse>> SetupMfa(CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user is null) return Unauthorized();

        var secret = _mfaService.GenerateBase32Secret();
        user.MfaSecretEncrypted = _mfaProtector.Protect(secret);
        user.MfaEnabled = false;
        await _db.SaveChangesAsync(ct);

        var uri = _mfaService.BuildOtpAuthUri(user.Username, "NEXUS IT Manager", secret);
        return Ok(new MfaSetupResponse(secret, uri));
    }

    [HttpPost("mfa/confirm")]
    [Authorize]
    public async Task<IActionResult> ConfirmMfa([FromBody] MfaConfirmRequest request, CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user is null || string.IsNullOrEmpty(user.MfaSecretEncrypted))
        {
            return BadRequest(new { message = "MFA setup has not been initiated." });
        }

        var secret = _mfaProtector.Unprotect(user.MfaSecretEncrypted);
        if (!_mfaService.VerifyTotp(secret, request.Code))
        {
            return BadRequest(new { message = "Invalid TOTP code." });
        }

        user.MfaEnabled = true;
        await _db.SaveChangesAsync(ct);

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(user.Id, "AUTH_MFA_ENABLED", "User", user.Id.ToString(), ip, null, ct);
        return NoContent();
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var hash = _tokenService.HashToken(request.RefreshToken);
        var session = await _db.Sessions
            .Include(s => s.User)
            .ThenInclude(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);

        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= DateTimeOffset.UtcNow || !session.User.IsActive)
        {
            return Unauthorized(new { message = "Invalid or expired refresh token." });
        }

        session.RevokedAt = DateTimeOffset.UtcNow;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        return Ok(await IssueSessionAsync(session.User, ip, ct));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] RefreshTokenRequest request, CancellationToken ct)
    {
        var hash = _tokenService.HashToken(request.RefreshToken);
        var session = await _db.Sessions.FirstOrDefaultAsync(s => s.RefreshTokenHash == hash, ct);
        if (session is not null && session.RevokedAt is null)
        {
            session.RevokedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserSummaryDto>> Me(CancellationToken ct)
    {
        var user = await GetCurrentUserAsync(ct);
        if (user is null) return Unauthorized();

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        return Ok(new UserSummaryDto(
            user.Id, user.Username, user.Email, user.FullName,
            user.MfaEnabled, user.IsActive, user.LastLoginAt, roles));
    }

    private async Task<LoginResponse> IssueSessionAsync(User user, string? ip, CancellationToken ct)
    {
        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        var accessToken = _tokenService.GenerateAccessToken(user.Id, user.Username, roles);
        var (rawRefresh, refreshHash) = _tokenService.GenerateRefreshToken();
        var expiresAt = DateTimeOffset.UtcNow.AddDays(_jwtOptions.RefreshTokenDays);

        _db.Sessions.Add(new Session
        {
            UserId = user.Id,
            RefreshTokenHash = refreshHash,
            IpAddress = ip,
            UserAgent = Request.Headers.UserAgent.ToString(),
            ExpiresAt = expiresAt
        });

        user.LastLoginAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(user.Id, "AUTH_LOGIN_SUCCESS", "User", user.Id.ToString(), ip, null, ct);

        return new LoginResponse(
            false,
            null,
            accessToken,
            rawRefresh,
            DateTimeOffset.UtcNow.AddMinutes(_jwtOptions.AccessTokenMinutes),
            new UserSummaryDto(user.Id, user.Username, user.Email, user.FullName, user.MfaEnabled, user.IsActive, user.LastLoginAt, roles));
    }

    private async Task<User?> GetCurrentUserAsync(CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        if (!Guid.TryParse(sub, out var userId)) return null;

        return await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive, ct);
    }
}
