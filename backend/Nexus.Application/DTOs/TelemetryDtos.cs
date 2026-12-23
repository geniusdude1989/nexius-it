using Nexus.Domain.Enums;

namespace Nexus.Application.DTOs;

public record HeartbeatIngestRequest(
    string? IpAddress,
    string AgentVersion,
    long UptimeSeconds,
    DateTimeOffset SentAtUtc);

public record VolumeIngestDto(
    string DriveLetter,
    string? Label,
    string? FileSystem,
    long TotalBytes,
    long UsedBytes,
    long FreeBytes,
    double FreePercent);

public record PerformanceMetricIngestRequest(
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
    IReadOnlyList<VolumeIngestDto> Volumes,
    DateTimeOffset RecordedAtUtc);

public record HardwareIngestDto(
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

public record OsIngestDto(
    string Name,
    string? Edition,
    string? Version,
    string? BuildNumber,
    string? Architecture,
    long UptimeSeconds,
    DateTimeOffset? LastBootAt);

public record DiskIngestDto(
    string Model,
    string? SerialNumber,
    string? InterfaceType,
    long CapacityBytes,
    string SmartHealthStatus);

public record NetworkInterfaceIngestDto(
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

public record SoftwareIngestDto(
    string Name,
    string? Version,
    string? Publisher,
    string? InstallDate);

public record InventoryIngestRequest(
    Guid BatchId,
    string AgentVersion,
    HardwareIngestDto Hardware,
    OsIngestDto OperatingSystem,
    IReadOnlyList<DiskIngestDto> Disks,
    IReadOnlyList<VolumeIngestDto> Volumes,
    IReadOnlyList<NetworkInterfaceIngestDto> NetworkInterfaces,
    IReadOnlyList<SoftwareIngestDto> Software,
    DateTimeOffset CollectedAtUtc);

public record CriticalEventIngestRequest(
    string Source,
    int? EventId,
    string Level,
    string Message,
    DateTimeOffset OccurredAtUtc);

public record DeviceListItemDto(
    Guid Id,
    Guid BranchId,
    string Hostname,
    string? DisplayName,
    string? AssetTag,
    DeviceCategory Category,
    DeviceStatus Status,
    string? PrimaryIpAddress,
    string? PrimaryMacAddress,
    string? AssignedOwner,
    string? AgentVersion,
    bool IsAgentManaged,
    DateTimeOffset? LastHeartbeatAt,
    DateTimeOffset? LastInventoryAt);

public record CreateManualDeviceRequest(
    Guid BranchId,
    string Hostname,
    string? DisplayName,
    string? AssetTag,
    DeviceCategory Category,
    string? PrimaryIpAddress,
    string? PrimaryMacAddress,
    string? AssignedOwner,
    string? TechnicianNotes);

public record UpdateDeviceMetadataRequest(
    string? DisplayName,
    string? AssetTag,
    DeviceCategory? Category,
    string? AssignedOwner,
    DateTimeOffset? PurchaseDate,
    DateTimeOffset? WarrantyExpiration,
    string? TechnicianNotes);

public record MetricPointDto(
    DateTimeOffset RecordedAt,
    double CpuUsagePercent,
    double RamUsagePercent,
    long RamUsedBytes,
    double DiskReadBytesPerSec,
    double DiskWriteBytesPerSec,
    long NetworkRxBytesPerSec,
    long NetworkTxBytesPerSec);

public record AlertDto(
    Guid Id,
    Guid DeviceId,
    string Hostname,
    string RuleCode,
    AlertSeverity Severity,
    AlertStatus Status,
    string Title,
    string Message,
    int OccurrenceCount,
    DateTimeOffset FirstTriggeredAt,
    DateTimeOffset LastTriggeredAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset? ResolvedAt);

public record DashboardOverviewDto(
    int TotalAssets,
    int OnlineDevices,
    int OfflineDevices,
    int WarningDevices,
    int CriticalDevices,
    int ActiveAlerts,
    double AverageCpuPercent,
    double AverageRamPercent,
    IReadOnlyList<AlertDto> RecentAlerts);
