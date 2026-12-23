using Nexus.Domain.Enums;

namespace Nexus.Application.DTOs;

public record CreateNetworkRequest(
    Guid BranchId,
    string Name,
    string Cidr,
    string? GatewayIp,
    string? DnsServer,
    string? Description);

public record NetworkDto(
    Guid Id,
    Guid BranchId,
    string Name,
    string Cidr,
    string? GatewayIp,
    string? DnsServer,
    string? Description);

public record StartDiscoveryScanRequest(
    Guid BranchId,
    string TargetCidr,
    string? SnmpCommunity = "public",
    string? SnmpV3Username = null,
    string? SnmpV3AuthPassword = null);

public record DiscoveryScanDto(
    Guid Id,
    Guid BranchId,
    string TargetCidr,
    string Status,
    int DevicesFound,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    string? ErrorMessage);

public record NetworkDeviceDto(
    Guid Id,
    Guid BranchId,
    string IpAddress,
    string? MacAddress,
    string? Hostname,
    string? Vendor,
    DeviceCategory Category,
    string? Model,
    bool SnmpAvailable,
    string? SnmpVersion,
    DeviceStatus Status,
    double? ResponseTimeMs,
    double PacketLossPercent,
    DateTimeOffset LastSeenAt);

public record UpdateNetworkDeviceCategoryRequest(DeviceCategory Category, string? Model, string? Hostname);

public record TopologyNodeDto(
    Guid Id,
    string Label,
    string IpAddress,
    string? MacAddress,
    DeviceCategory Category,
    DeviceStatus Status,
    string? Vendor,
    double? ResponseTimeMs,
    bool SnmpAvailable);

public record TopologyEdgeDto(
    Guid Id,
    Guid SourceDeviceId,
    Guid TargetDeviceId,
    string DiscoveryProtocol,
    string? Details,
    DateTimeOffset LastVerifiedAt);

public record TopologyGraphDto(
    IReadOnlyList<TopologyNodeDto> Nodes,
    IReadOnlyList<TopologyEdgeDto> Edges);

public record NetworkDiagnosticsDto(
    int TotalNetworkDevices,
    int ReachableDevices,
    int UnreachableDevices,
    double AverageLatencyMs,
    double AveragePacketLossPercent,
    bool GatewayReachable,
    string? GatewayIp,
    bool DnsResolutionHealthy,
    int DuplicateIpCount);
