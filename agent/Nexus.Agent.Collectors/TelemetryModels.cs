namespace Nexus.Agent.Collectors;

public sealed record HardwareSnapshot(
    string HardwareFingerprintHash,
    string Hostname,
    string? Manufacturer,
    string? Model,
    string? SerialNumber,
    string? SmbiosUuid,
    string? CpuModel,
    int CpuCores,
    int LogicalProcessors,
    long TotalRamBytes,
    string? Motherboard,
    string? BiosVersion,
    string? GpuModel);

public sealed record OsSnapshot(
    string Name,
    string? Edition,
    string? Version,
    string? BuildNumber,
    string? Architecture,
    long UptimeSeconds,
    DateTimeOffset? LastBootAt);

public sealed record DiskSnapshot(
    string Model,
    string? SerialNumber,
    string? InterfaceType,
    long CapacityBytes,
    string SmartHealthStatus);

public sealed record VolumeSnapshot(
    string DriveLetter,
    string? Label,
    string? FileSystem,
    long TotalBytes,
    long UsedBytes,
    long FreeBytes,
    double FreePercent);

public sealed record NetworkInterfaceSnapshot(
    string Name,
    string? Description,
    string? MacAddress,
    string? IPv4Address,
    string? IPv6Address,
    string? Gateway,
    string? DnsServers,
    long LinkSpeedBps,
    string OperationalStatus,
    long BytesReceived,
    long BytesSent,
    long InterfaceErrors);

public sealed record SoftwareSnapshot(
    string Name,
    string? Version,
    string? Publisher,
    string? InstallDate);

public sealed record InventorySnapshot(
    Guid BatchId,
    string AgentVersion,
    HardwareSnapshot Hardware,
    OsSnapshot OperatingSystem,
    IReadOnlyList<DiskSnapshot> Disks,
    IReadOnlyList<VolumeSnapshot> Volumes,
    IReadOnlyList<NetworkInterfaceSnapshot> NetworkInterfaces,
    IReadOnlyList<SoftwareSnapshot> Software,
    DateTimeOffset CollectedAtUtc);

public sealed record PerformanceMetricSample(
    Guid BatchId,
    double CpuUsagePercent,
    long RamUsedBytes,
    long RamAvailableBytes,
    double RamUsagePercent,
    double DiskReadBytesPerSec,
    double DiskWriteBytesPerSec,
    double DiskQueueLength,
    long NetworkRxBytesPerSec,
    long NetworkTxBytesPerSec,
    IReadOnlyList<VolumeSnapshot> Volumes,
    DateTimeOffset RecordedAtUtc);

public sealed record HeartbeatPayload(
    string? IpAddress,
    string AgentVersion,
    long UptimeSeconds,
    DateTimeOffset SentAtUtc);

public sealed record CriticalEventPayload(
    string Source,
    int? EventId,
    string Level,
    string Message,
    DateTimeOffset OccurredAtUtc);
