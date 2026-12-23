using System.Net;
using System.Net.NetworkInformation;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nexus.Application.DTOs;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Network;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1")]
[Authorize]
public class NetworkController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly NetworkDiscoveryEngine _engine;
    private readonly IAuditService _audit;

    public NetworkController(NexusDbContext db, NetworkDiscoveryEngine engine, IAuditService audit)
    {
        _db = db;
        _engine = engine;
        _audit = audit;
    }

    [HttpGet("networks")]
    public async Task<ActionResult<IReadOnlyList<NetworkDto>>> ListNetworks(CancellationToken ct)
    {
        var items = await _db.Networks
            .AsNoTracking()
            .OrderBy(n => n.Name)
            .Select(n => new NetworkDto(n.Id, n.BranchId, n.Name, n.Cidr, n.GatewayIp, n.DnsServer, n.Description))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost("networks")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<ActionResult<NetworkDto>> CreateNetwork([FromBody] CreateNetworkRequest request, CancellationToken ct)
    {
        CidrRangeHelper.ExpandIpv4Cidr(request.Cidr, maxHosts: 1);

        var network = new Nexus.Domain.Entities.Network
        {
            BranchId = request.BranchId,
            Name = request.Name.Trim(),
            Cidr = request.Cidr.Trim(),
            GatewayIp = request.GatewayIp,
            DnsServer = request.DnsServer,
            Description = request.Description
        };

        _db.Networks.Add(network);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(ListNetworks), new { id = network.Id },
            new NetworkDto(network.Id, network.BranchId, network.Name, network.Cidr, network.GatewayIp, network.DnsServer, network.Description));
    }

    [HttpGet("discovery/scans")]
    public async Task<ActionResult<IReadOnlyList<DiscoveryScanDto>>> ListScans(CancellationToken ct)
    {
        var scans = await _db.DiscoveryScans
            .AsNoTracking()
            .OrderByDescending(s => s.StartedAt)
            .Take(50)
            .Select(s => new DiscoveryScanDto(s.Id, s.BranchId, s.TargetCidr, s.Status, s.DevicesFound, s.StartedAt, s.CompletedAt, s.ErrorMessage))
            .ToListAsync(ct);

        return Ok(scans);
    }

    [HttpPost("discovery/scans")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<ActionResult<DiscoveryScanDto>> StartScan([FromBody] StartDiscoveryScanRequest request, CancellationToken ct)
    {
        var actorId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var aid) ? aid : (Guid?)null;
        var scan = await _engine.RunScanAsync(
            request.BranchId,
            request.TargetCidr,
            actorId,
            request.SnmpCommunity,
            request.SnmpV3Username,
            request.SnmpV3AuthPassword,
            ct);

        await _audit.RecordAsync(actorId, "NETWORK_DISCOVERY_SCAN", "DiscoveryScan", scan.Id.ToString(),
            HttpContext.Connection.RemoteIpAddress?.ToString(), new { scan.TargetCidr, scan.DevicesFound, scan.Status }, ct);

        return Ok(new DiscoveryScanDto(scan.Id, scan.BranchId, scan.TargetCidr, scan.Status, scan.DevicesFound, scan.StartedAt, scan.CompletedAt, scan.ErrorMessage));
    }

    [HttpGet("network-devices")]
    public async Task<ActionResult<IReadOnlyList<NetworkDeviceDto>>> ListNetworkDevices([FromQuery] Guid? branchId, CancellationToken ct)
    {
        var q = _db.NetworkDevices.AsNoTracking().AsQueryable();
        if (branchId.HasValue) q = q.Where(d => d.BranchId == branchId.Value);

        var items = await q
            .OrderBy(d => d.IpAddress)
            .Select(d => new NetworkDeviceDto(
                d.Id, d.BranchId, d.IpAddress, d.MacAddress, d.Hostname, d.Vendor,
                d.Category, d.Model, d.SnmpAvailable, d.SnmpVersion, d.Status,
                d.ResponseTimeMs, d.PacketLossPercent, d.LastSeenAt))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPatch("network-devices/{id:guid}")]
    [Authorize(Policy = NexusPolicies.ManageOrganization)]
    public async Task<IActionResult> UpdateNetworkDevice(Guid id, [FromBody] UpdateNetworkDeviceCategoryRequest request, CancellationToken ct)
    {
        var dev = await _db.NetworkDevices.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (dev is null) return NotFound();

        dev.Category = request.Category;
        if (request.Model is not null) dev.Model = request.Model;
        if (request.Hostname is not null) dev.Hostname = request.Hostname;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("topology")]
    public async Task<ActionResult<TopologyGraphDto>> GetTopology([FromQuery] Guid? branchId, CancellationToken ct)
    {
        var devQuery = _db.NetworkDevices.AsNoTracking().AsQueryable();
        var connQuery = _db.NetworkConnections.AsNoTracking().AsQueryable();

        if (branchId.HasValue)
        {
            devQuery = devQuery.Where(d => d.BranchId == branchId.Value);
            connQuery = connQuery.Where(c => c.BranchId == branchId.Value);
        }

        var nodes = await devQuery
            .Select(d => new TopologyNodeDto(
                d.Id,
                string.IsNullOrWhiteSpace(d.Hostname) ? d.IpAddress : d.Hostname,
                d.IpAddress,
                d.MacAddress,
                d.Category,
                d.Status,
                d.Vendor,
                d.ResponseTimeMs,
                d.SnmpAvailable))
            .ToListAsync(ct);

        var edges = await connQuery
            .Select(c => new TopologyEdgeDto(c.Id, c.SourceDeviceId, c.TargetDeviceId, c.DiscoveryProtocol, c.Details, c.LastVerifiedAt))
            .ToListAsync(ct);

        return Ok(new TopologyGraphDto(nodes, edges));
    }

    [HttpGet("network-monitoring/diagnostics")]
    public async Task<ActionResult<NetworkDiagnosticsDto>> GetDiagnostics(CancellationToken ct)
    {
        var devices = await _db.NetworkDevices.AsNoTracking().ToListAsync(ct);
        var reachable = devices.Count(d => d.Status != DeviceStatus.Offline);
        var avgLatency = devices.Where(d => d.ResponseTimeMs.HasValue).Select(d => d.ResponseTimeMs!.Value).DefaultIfEmpty(0).Average();
        var avgLoss = devices.Select(d => d.PacketLossPercent).DefaultIfEmpty(0).Average();

        var gatewayIp = await _db.Networks.AsNoTracking().Select(n => n.GatewayIp).FirstOrDefaultAsync(g => g != null, ct);
        var gwReachable = false;
        if (!string.IsNullOrWhiteSpace(gatewayIp))
        {
            try
            {
                using var ping = new Ping();
                var r = await ping.SendPingAsync(gatewayIp, 800);
                gwReachable = r.Status == IPStatus.Success;
            }
            catch { }
        }

        var dnsOk = false;
        try
        {
            await Dns.GetHostEntryAsync("localhost");
            dnsOk = true;
        }
        catch { }

        var dupIps = devices.GroupBy(d => d.IpAddress).Count(g => g.Count() > 1);

        return Ok(new NetworkDiagnosticsDto(
            devices.Count,
            reachable,
            devices.Count - reachable,
            Math.Round(avgLatency, 2),
            Math.Round(avgLoss, 2),
            gwReachable,
            gatewayIp,
            dnsOk,
            dupIps));
    }
}
