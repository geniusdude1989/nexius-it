using Nexus.Domain.Enums;

namespace Nexus.Domain.Entities;

public class Network
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Cidr { get; set; } = string.Empty;
    public string? GatewayIp { get; set; }
    public string? DnsServer { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Branch Branch { get; set; } = null!;
    public ICollection<Subnet> Subnets { get; set; } = new List<Subnet>();
}

public class Subnet
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NetworkId { get; set; }
    public string Cidr { get; set; } = string.Empty;
    public int? VlanId { get; set; }
    public string? DhcpRangeStart { get; set; }
    public string? DhcpRangeEnd { get; set; }

    public Network Network { get; set; } = null!;
}

public class NetworkVlan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public int VlanNumber { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class NetworkDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid? LinkedDeviceId { get; set; }
    public string IpAddress { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string? Hostname { get; set; }
    public string? Vendor { get; set; }
    public DeviceCategory Category { get; set; } = DeviceCategory.Unknown;
    public string? Model { get; set; }
    public string? SysDescr { get; set; }
    public string? SysObjectId { get; set; }
    public bool SnmpAvailable { get; set; }
    public string? SnmpVersion { get; set; }
    public DeviceStatus Status { get; set; } = DeviceStatus.Online;
    public double? ResponseTimeMs { get; set; }
    public double PacketLossPercent { get; set; }
    public DateTimeOffset LastSeenAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<NetworkInterface> Interfaces { get; set; } = new List<NetworkInterface>();
}

public class NetworkInterface
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NetworkDeviceId { get; set; }
    public int IfIndex { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? MacAddress { get; set; }
    public string AdminStatus { get; set; } = "Unknown";
    public string OperStatus { get; set; } = "Unknown";
    public long SpeedBps { get; set; }
    public int? VlanId { get; set; }
    public long InOctets { get; set; }
    public long OutOctets { get; set; }
    public long InErrors { get; set; }
    public long OutErrors { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public NetworkDevice NetworkDevice { get; set; } = null!;
}

public class NetworkConnection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid SourceDeviceId { get; set; }
    public Guid? SourceInterfaceId { get; set; }
    public Guid TargetDeviceId { get; set; }
    public Guid? TargetInterfaceId { get; set; }
    public string DiscoveryProtocol { get; set; } = string.Empty; // LLDP, CDP, MAC_TABLE, GATEWAY
    public string? Details { get; set; }
    public DateTimeOffset LastVerifiedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class DiscoveryScan
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid? StartedByUserId { get; set; }
    public string TargetCidr { get; set; } = string.Empty;
    public string Status { get; set; } = "Running";
    public int DevicesFound { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public class NetworkMetric
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NetworkDeviceId { get; set; }
    public double LatencyMs { get; set; }
    public double PacketLossPercent { get; set; }
    public bool IsReachable { get; set; }
    public DateTimeOffset RecordedAt { get; set; } = DateTimeOffset.UtcNow;
}
