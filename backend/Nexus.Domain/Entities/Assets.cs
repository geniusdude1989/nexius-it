using Nexus.Domain.Enums;

namespace Nexus.Domain.Entities;

public class Device
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? LocationId { get; set; }

    /// <summary>
    /// Stable hardware identity hash (SMBIOS UUID + Motherboard serial + primary MACs)
    /// so IP/hostname changes never create a duplicate asset.
    /// </summary>
    public string? HardwareFingerprintHash { get; set; }

    public string Hostname { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string? AssetTag { get; set; }
    public DeviceCategory Category { get; set; } = DeviceCategory.Unknown;
    public DeviceStatus Status { get; set; } = DeviceStatus.Pending;

    public string? PrimaryIpAddress { get; set; }
    public string? PrimaryMacAddress { get; set; }
    public string? AssignedOwner { get; set; }
    public string? AgentVersion { get; set; }
    public bool IsAgentManaged { get; set; }

    public DateTimeOffset? PurchaseDate { get; set; }
    public DateTimeOffset? WarrantyExpiration { get; set; }
    public string? TechnicianNotes { get; set; }

    public DateTimeOffset? LastHeartbeatAt { get; set; }
    public DateTimeOffset? LastInventoryAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Branch Branch { get; set; } = null!;
    public Department? Department { get; set; }
    public Location? Location { get; set; }

    public DeviceHardware? Hardware { get; set; }
    public DeviceOperatingSystem? OperatingSystem { get; set; }
    public ICollection<DeviceNetworkInterface> NetworkInterfaces { get; set; } = new List<DeviceNetworkInterface>();
    public ICollection<DeviceDisk> Disks { get; set; } = new List<DeviceDisk>();
    public ICollection<DeviceVolume> Volumes { get; set; } = new List<DeviceVolume>();
    public ICollection<DeviceSoftware> Software { get; set; } = new List<DeviceSoftware>();
    public ICollection<DeviceCertificate> Certificates { get; set; } = new List<DeviceCertificate>();
    public ICollection<DeviceHistory> History { get; set; } = new List<DeviceHistory>();
}

public class DeviceHardware
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? SerialNumber { get; set; }
    public string? SmbiosUuid { get; set; }
    public string? CpuModel { get; set; }
    public int CpuCores { get; set; }
    public int LogicalProcessors { get; set; }
    public long TotalRamBytes { get; set; }
    public string? Motherboard { get; set; }
    public string? BiosVersion { get; set; }
    public string? GpuModel { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class DeviceOperatingSystem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Edition { get; set; }
    public string? Version { get; set; }
    public string? BuildNumber { get; set; }
    public string? Architecture { get; set; }
    public long UptimeSeconds { get; set; }
    public DateTimeOffset? LastBootAt { get; set; }
    public string? AntivirusStatus { get; set; }
    public string? WindowsUpdateStatus { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class DeviceNetworkInterface
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? MacAddress { get; set; }
    public string? IPv4Address { get; set; }
    public string? IPv6Address { get; set; }
    public string? Gateway { get; set; }
    public string? DnsServers { get; set; }
    public long LinkSpeedBps { get; set; }
    public string OperationalStatus { get; set; } = "Unknown";
    public long BytesReceived { get; set; }
    public long BytesSent { get; set; }
    public long InterfaceErrors { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class DeviceDisk
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string Model { get; set; } = string.Empty;
    public string? SerialNumber { get; set; }
    public string? InterfaceType { get; set; }
    public long CapacityBytes { get; set; }
    public string SmartHealthStatus { get; set; } = "Unknown";
    public int? TemperatureCelsius { get; set; }
    public int? WearLevelPercent { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class DeviceVolume
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string DriveLetter { get; set; } = string.Empty;
    public string? Label { get; set; }
    public string? FileSystem { get; set; }
    public long TotalBytes { get; set; }
    public long UsedBytes { get; set; }
    public long FreeBytes { get; set; }
    public double FreePercent { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class DeviceSoftware
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Version { get; set; }
    public string? Publisher { get; set; }
    public string? InstallDate { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class DeviceHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset RecordedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}
