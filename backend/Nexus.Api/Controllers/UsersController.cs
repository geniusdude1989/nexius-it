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
[Route("api/v1/users")]
[Authorize(Policy = NexusPolicies.ManageUsers)]
public class UsersController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuditService _audit;

    public UsersController(NexusDbContext db, IPasswordHasher passwordHasher, IAuditService audit)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserSummaryDto>>> ListUsers(CancellationToken ct)
    {
        var users = await _db.Users
            .AsNoTracking()
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .OrderBy(u => u.Username)
            .Select(u => new UserSummaryDto(
                u.Id,
                u.Username,
                u.Email,
                u.FullName,
                u.MfaEnabled,
                u.IsActive,
                u.LastLoginAt,
                u.UserRoles.Select(ur => ur.Role.Name).ToList()))
            .ToListAsync(ct);

        return Ok(users);
    }

    [HttpGet("~/api/v1/roles")]
    public async Task<ActionResult<object>> ListRoles(CancellationToken ct)
    {
        var roles = await _db.Roles
            .AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new { r.Id, r.Name, r.Description })
            .ToListAsync(ct);

        return Ok(roles);
    }

    [HttpPost]
    public async Task<ActionResult<UserSummaryDto>> CreateUser([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        if (await _db.Users.AnyAsync(u => u.Username == request.Username || u.Email == request.Email, ct))
        {
            return Conflict(new { message = "Username or email already exists." });
        }

        var roles = await _db.Roles.Where(r => request.Roles.Contains(r.Name)).ToListAsync(ct);
        if (roles.Count != request.Roles.Count)
        {
            return BadRequest(new { message = "One or more specified roles do not exist." });
        }

        var user = new User
        {
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            FullName = request.FullName.Trim(),
            PasswordHash = _passwordHasher.HashPassword(request.Password),
            IsActive = true
        };

        foreach (var role in roles)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (Guid?)null;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(actorId, "USER_CREATED", "User", user.Id.ToString(), ip, new { user.Username, request.Roles }, ct);

        return CreatedAtAction(nameof(ListUsers), new { id = user.Id }, new UserSummaryDto(
            user.Id, user.Username, user.Email, user.FullName, user.MfaEnabled, user.IsActive, user.LastLoginAt,
            roles.Select(r => r.Name).ToList()));
    }

    [HttpPut("{id:guid}/roles")]
    public async Task<IActionResult> UpdateUserRoles(Guid id, [FromBody] UpdateUserRolesRequest request, CancellationToken ct)
    {
        var user = await _db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        var roles = await _db.Roles.Where(r => request.Roles.Contains(r.Name)).ToListAsync(ct);
        if (roles.Count != request.Roles.Count)
        {
            return BadRequest(new { message = "One or more specified roles do not exist." });
        }

        user.UserRoles.Clear();
        foreach (var role in roles)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(actorId, "USER_ROLES_UPDATED", "User", user.Id.ToString(), ip, new { request.Roles }, ct);

        return NoContent();
    }
}
