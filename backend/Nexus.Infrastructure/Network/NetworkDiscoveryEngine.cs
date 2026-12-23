using System.Net;
using System.Net.NetworkInformation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Network;

public sealed class NetworkDiscoveryEngine
{
    private readonly NexusDbContext _db;
    private readonly SnmpDiscoveryClient _snmp = new();
    private readonly ILogger<NetworkDiscoveryEngine> _logger;

    public NetworkDiscoveryEngine(NexusDbContext db, ILogger<NetworkDiscoveryEngine> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<DiscoveryScan> RunScanAsync(
        Guid branchId,
        string targetCidr,
        Guid? startedByUserId,
        string? snmpCommunity,
        string? snmpV3User,
        string? snmpV3AuthPass,
        CancellationToken ct = default)
    {
        var scan = new DiscoveryScan
        {
            BranchId = branchId,
            StartedByUserId = startedByUserId,
            TargetCidr = targetCidr,
            Status = "Running",
            StartedAt = DateTimeOffset.UtcNow
        };
        _db.DiscoveryScans.Add(scan);
        await _db.SaveChangesAsync(ct);

        try
        {
            var targets = CidrRangeHelper.ExpandIpv4Cidr(targetCidr);
            var semaphore = new SemaphoreSlim(32);
            var discovered = new List<(IPAddress Ip, double RttMs, string? Mac, string? Hostname, SnmpDeviceProfile? Snmp)>();
            var sync = new object();

            var tasks = targets.Select(async ip =>
            {
                await semaphore.WaitAsync(ct);
                try
                {
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(ip, 800);
                    if (reply.Status != IPStatus.Success) return;

                    var mac = WindowsArpAndOuiResolver.ResolveMacAddress(ip);
                    string? hostname = null;
                    try
                    {
                        var dnsTask = Dns.GetHostEntryAsync(ip);
                        if (await Task.WhenAny(dnsTask, Task.Delay(500, ct)) == dnsTask)
                        {
                            hostname = (await dnsTask).HostName;
                        }
                    }
                    catch { }

                    var snmp = await _snmp.ProbeAsync(ip, snmpCommunity, snmpV3User, snmpV3AuthPass, ct);

                    lock (sync)
                    {
                        discovered.Add((ip, reply.RoundtripTime, mac, hostname ?? snmp?.SysName, snmp));
                    }
                }
                catch
                {
                    // Skip unreachable host
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);

            var now = DateTimeOffset.UtcNow;
            var deviceMapByIp = new Dictionary<string, NetworkDevice>();
            var deviceMapByMac = new Dictionary<string, NetworkDevice>(StringComparer.OrdinalIgnoreCase);
            var deviceMapByName = new Dictionary<string, NetworkDevice>(StringComparer.OrdinalIgnoreCase);
            var snmpProfiles = new Dictionary<Guid, SnmpDeviceProfile>();

            foreach (var item in discovered)
            {
                var ipStr = item.Ip.ToString();
                var entity = await _db.NetworkDevices
                    .Include(d => d.Interfaces)
                    .FirstOrDefaultAsync(d => d.BranchId == branchId && d.IpAddress == ipStr, ct);

                if (entity is null)
                {
                    entity = new NetworkDevice
                    {
                        BranchId = branchId,
                        IpAddress = ipStr,
                        CreatedAt = now
                    };
                    _db.NetworkDevices.Add(entity);
                }

                entity.MacAddress = item.Mac ?? entity.MacAddress;
                entity.Hostname = item.Hostname ?? entity.Hostname;
                entity.Vendor = WindowsArpAndOuiResolver.LookupVendor(entity.MacAddress) ?? entity.Vendor;
                entity.ResponseTimeMs = item.RttMs;
                entity.PacketLossPercent = 0;
                entity.Status = DeviceStatus.Online;
                entity.LastSeenAt = now;

                if (item.Snmp is not null)
                {
                    entity.SnmpAvailable = true;
                    entity.SnmpVersion = item.Snmp.Version;
                    entity.SysDescr = item.Snmp.SysDescr;
                    entity.SysObjectId = item.Snmp.SysObjectId;
                    entity.Category = ClassifyFromSnmp(item.Snmp.SysDescr, entity.Category);

                    _db.NetworkInterfaces.RemoveRange(entity.Interfaces);
                    foreach (var iface in item.Snmp.Interfaces)
                    {
                        _db.NetworkInterfaces.Add(new Nexus.Domain.Entities.NetworkInterface
                        {
                            NetworkDeviceId = entity.Id,
                            IfIndex = iface.IfIndex,
                            Name = iface.Name,
                            MacAddress = iface.MacAddress,
                            AdminStatus = iface.AdminStatus,
                            OperStatus = iface.OperStatus,
                            SpeedBps = iface.SpeedBps,
                            InOctets = iface.InOctets,
                            OutOctets = iface.OutOctets,
                            InErrors = iface.InErrors,
                            OutErrors = iface.OutErrors,
                            UpdatedAt = now
                        });
                    }
                    snmpProfiles[entity.Id] = item.Snmp;
                }

                // Link to agent-managed device if IP/MAC matches
                var linked = await _db.Devices.AsNoTracking()
                    .FirstOrDefaultAsync(d => d.BranchId == branchId &&
                        (d.PrimaryIpAddress == ipStr || (entity.MacAddress != null && d.PrimaryMacAddress == entity.MacAddress)), ct);
                if (linked is not null)
                {
                    entity.LinkedDeviceId = linked.Id;
                    if (entity.Category == DeviceCategory.Unknown) entity.Category = linked.Category;
                }

                deviceMapByIp[ipStr] = entity;
                if (!string.IsNullOrEmpty(entity.MacAddress)) deviceMapByMac[entity.MacAddress] = entity;
                if (!string.IsNullOrEmpty(entity.Hostname)) deviceMapByName[entity.Hostname] = entity;
            }

            await _db.SaveChangesAsync(ct);

            // Evidence-based topology edges ONLY (LLDP + Switch MAC Table)
            foreach (var (sourceId, profile) in snmpProfiles)
            {
                foreach (var neighborName in profile.LldpNeighborNames)
                {
                    if (deviceMapByName.TryGetValue(neighborName, out var target) && target.Id != sourceId)
                    {
                        await UpsertConnectionAsync(branchId, sourceId, target.Id, "LLDP", $"LLDP neighbor {neighborName}", now, ct);
                    }
                }

                foreach (var mac in profile.BridgeMacAddresses)
                {
                    if (deviceMapByMac.TryGetValue(mac, out var target) && target.Id != sourceId)
                    {
                        await UpsertConnectionAsync(branchId, sourceId, target.Id, "MAC_TABLE", $"Learned MAC {mac}", now, ct);
                    }
                }
            }

            scan.Status = "Completed";
            scan.DevicesFound = discovered.Count;
            scan.CompletedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Discovery scan failed for {Cidr}", targetCidr);
            scan.Status = "Failed";
            scan.ErrorMessage = ex.Message;
            scan.CompletedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return scan;
    }

    private async Task UpsertConnectionAsync(
        Guid branchId,
        Guid sourceId,
        Guid targetId,
        string protocol,
        string details,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var existing = await _db.NetworkConnections.FirstOrDefaultAsync(c =>
            c.BranchId == branchId &&
            c.SourceDeviceId == sourceId &&
            c.TargetDeviceId == targetId &&
            c.DiscoveryProtocol == protocol, ct);

        if (existing is not null)
        {
            existing.Details = details;
            existing.LastVerifiedAt = now;
            return;
        }

        _db.NetworkConnections.Add(new NetworkConnection
        {
            BranchId = branchId,
            SourceDeviceId = sourceId,
            TargetDeviceId = targetId,
            DiscoveryProtocol = protocol,
            Details = details,
            LastVerifiedAt = now
        });
    }

    private static DeviceCategory ClassifyFromSnmp(string? sysDescr, DeviceCategory current)
    {
        if (string.IsNullOrWhiteSpace(sysDescr)) return current;
        var d = sysDescr.ToLowerInvariant();
        if (d.Contains("opnsense") || d.Contains("pfsense") || d.Contains("fortigate") || d.Contains("firewall")) return DeviceCategory.Firewall;
        if (d.Contains("switch") || d.Contains("catalyst") || d.Contains("procurve") || d.Contains("edgeswitch")) return DeviceCategory.Switch;
        if (d.Contains("router") || d.Contains("mikrotik") || d.Contains("routeros")) return DeviceCategory.Router;
        if (d.Contains("unifi") || d.Contains("access point") || d.Contains("ap-")) return DeviceCategory.AccessPoint;
        if (d.Contains("printer") || d.Contains("laserjet") || d.Contains("brother") || d.Contains("canon")) return DeviceCategory.Printer;
        if (d.Contains("synology") || d.Contains("qnap") || d.Contains("nas")) return DeviceCategory.Nas;
        if (d.Contains("windows server") || d.Contains("linux")) return DeviceCategory.Server;
        return current;
    }
}
