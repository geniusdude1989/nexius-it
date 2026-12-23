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
[Route("api/v1/branches")]
[Authorize]
public class BranchesController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IAuditService _audit;

    public BranchesController(NexusDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BranchDto>>> ListBranches(CancellationToken ct)
    {
        var branches = await _db.Branches
            .AsNoTracking()
            .OrderBy(b => b.Name)
            .Select(b => new BranchDto(b.Id, b.OrganizationId, b.Name, b.Code, b.TimeZone, b.Address, b.IsActive))
            .ToListAsync(ct);

        return Ok(branches);
    }

    [HttpPost]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<ActionResult<BranchDto>> CreateBranch([FromBody] CreateBranchRequest request, CancellationToken ct)
    {
        var orgExists = await _db.Organizations.AnyAsync(o => o.Id == request.OrganizationId, ct);
        if (!orgExists)
        {
            return BadRequest(new { message = "Organization does not exist." });
        }

        var branch = new Branch
        {
            OrganizationId = request.OrganizationId,
            Name = request.Name.Trim(),
            Code = request.Code.Trim().ToUpperInvariant(),
            TimeZone = request.TimeZone,
            Address = request.Address,
            IsActive = true
        };

        _db.Branches.Add(branch);
        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(actorId, "BRANCH_CREATED", "Branch", branch.Id.ToString(), ip, new { branch.Name, branch.Code }, ct);

        return CreatedAtAction(nameof(ListBranches), new { id = branch.Id },
            new BranchDto(branch.Id, branch.OrganizationId, branch.Name, branch.Code, branch.TimeZone, branch.Address, branch.IsActive));
    }
}
