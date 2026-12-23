using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/devices")]
[Authorize]
public class DevicesController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly IAuditService _audit;

    public DevicesController(NexusDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DeviceListItemDto>>> ListDevices(
        [FromQuery] string? search,
        [FromQuery] Guid? branchId,
        [FromQuery] DeviceCategory? category,
        [FromQuery] DeviceStatus? status,
        CancellationToken ct)
    {
        var query = _db.Devices.AsNoTracking().AsQueryable();

        if (branchId.HasValue) query = query.Where(d => d.BranchId == branchId.Value);
        if (category.HasValue) query = query.Where(d => d.Category == category.Value);
        if (status.HasValue) query = query.Where(d => d.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d =>
                d.Hostname.ToLower().Contains(term) ||
                (d.DisplayName != null && d.DisplayName.ToLower().Contains(term)) ||
                (d.PrimaryIpAddress != null && d.PrimaryIpAddress.ToLower().Contains(term)) ||
                (d.AssetTag != null && d.AssetTag.ToLower().Contains(term)));
        }

        var items = await query
            .OrderBy(d => d.Hostname)
            .Select(d => new DeviceListItemDto(
                d.Id, d.BranchId, d.Hostname, d.DisplayName, d.AssetTag,
                d.Category, d.Status, d.PrimaryIpAddress, d.PrimaryMacAddress,
                d.AssignedOwner, d.AgentVersion, d.IsAgentManaged, d.LastHeartbeatAt, d.LastInventoryAt))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost]
    [Authorize(Policy = NexusPolicies.ManageAssets)]
    public async Task<ActionResult<DeviceListItemDto>> CreateManualDevice([FromBody] CreateManualDeviceRequest request, CancellationToken ct)
    {
        var device = new Device
        {
            BranchId = request.BranchId,
            Hostname = request.Hostname.Trim(),
            DisplayName = request.DisplayName,
            AssetTag = request.AssetTag,
            Category = request.Category,
            Status = DeviceStatus.Pending,
            PrimaryIpAddress = request.PrimaryIpAddress,
            PrimaryMacAddress = request.PrimaryMacAddress,
            AssignedOwner = request.AssignedOwner,
            TechnicianNotes = request.TechnicianNotes,
            IsAgentManaged = false
        };

        _db.Devices.Add(device);
        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(actorId, "DEVICE_MANUAL_CREATED", "Device", device.Id.ToString(), ip, new { device.Hostname }, ct);

        return CreatedAtAction(nameof(GetDevice), new { id = device.Id }, new DeviceListItemDto(
            device.Id, device.BranchId, device.Hostname, device.DisplayName, device.AssetTag,
            device.Category, device.Status, device.PrimaryIpAddress, device.PrimaryMacAddress,
            device.AssignedOwner, device.AgentVersion, device.IsAgentManaged, device.LastHeartbeatAt, device.LastInventoryAt));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<object>> GetDevice(Guid id, CancellationToken ct)
    {
        var device = await _db.Devices
            .AsNoTracking()
            .Include(d => d.Hardware)
            .Include(d => d.OperatingSystem)
            .Include(d => d.Disks)
            .Include(d => d.Volumes)
            .Include(d => d.NetworkInterfaces)
            .Include(d => d.Software.OrderBy(s => s.Name))
            .Include(d => d.History.OrderByDescending(h => h.RecordedAt).Take(50))
            .FirstOrDefaultAsync(d => d.Id == id, ct);

        if (device is null) return NotFound();

        return Ok(new
        {
            device.Id,
            device.BranchId,
            device.Hostname,
            device.DisplayName,
            device.AssetTag,
            device.Category,
            device.Status,
            device.PrimaryIpAddress,
            device.PrimaryMacAddress,
            device.AssignedOwner,
            device.AgentVersion,
            device.IsAgentManaged,
            device.PurchaseDate,
            device.WarrantyExpiration,
            device.TechnicianNotes,
            device.LastHeartbeatAt,
            device.LastInventoryAt,
            device.Hardware,
            device.OperatingSystem,
            device.Disks,
            device.Volumes,
            device.NetworkInterfaces,
            device.Software,
            device.History
        });
    }

    [HttpPatch("{id:guid}")]
    [Authorize(Policy = NexusPolicies.ManageAssets)]
    public async Task<IActionResult> UpdateDeviceMetadata(Guid id, [FromBody] UpdateDeviceMetadataRequest request, CancellationToken ct)
    {
        var device = await _db.Devices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (device is null) return NotFound();

        if (request.DisplayName is not null) device.DisplayName = request.DisplayName;
        if (request.AssetTag is not null) device.AssetTag = request.AssetTag;
        if (request.Category.HasValue) device.Category = request.Category.Value;
        if (request.AssignedOwner is not null) device.AssignedOwner = request.AssignedOwner;
        if (request.PurchaseDate.HasValue) device.PurchaseDate = request.PurchaseDate;
        if (request.WarrantyExpiration.HasValue) device.WarrantyExpiration = request.WarrantyExpiration;
        if (request.TechnicianNotes is not null) device.TechnicianNotes = request.TechnicianNotes;
        device.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);

        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _audit.RecordAsync(actorId, "DEVICE_UPDATED", "Device", device.Id.ToString(), ip, request, ct);

        return NoContent();
    }

    [HttpGet("{id:guid}/metrics")]
    public async Task<ActionResult<IReadOnlyList<MetricPointDto>>> GetMetrics(
        Guid id,
        [FromQuery] int hours = 24,
        CancellationToken ct = default)
    {
        var since = DateTimeOffset.UtcNow.AddHours(-Math.Clamp(hours, 1, 720));
        var metrics = await _db.DeviceMetrics
            .AsNoTracking()
            .Where(m => m.DeviceId == id && m.RecordedAt >= since)
            .OrderBy(m => m.RecordedAt)
            .Select(m => new MetricPointDto(
                m.RecordedAt,
                m.CpuUsagePercent,
                m.RamUsagePercent,
                m.RamUsedBytes,
                m.DiskReadBytesPerSec,
                m.DiskWriteBytesPerSec,
                m.NetworkRxBytesPerSec,
                m.NetworkTxBytesPerSec))
            .ToListAsync(ct);

        return Ok(metrics);
    }
}
