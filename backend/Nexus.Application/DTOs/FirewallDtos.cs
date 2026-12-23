namespace Nexus.Application.DTOs;

public record RegisterFirewallGatewayRequest(
    Guid BranchId,
    string Name,
    string Platform,
    string ManagementUrl,
    string ApiKey,
    string ApiSecret,
    bool VerifyTlsCertificate = true);

public record FirewallGatewayDto(
    Guid Id,
    Guid BranchId,
    string Name,
    string Platform,
    string ManagementUrl,
    bool IsActive,
    DateTimeOffset? LastSyncAt);

public record CreateFirewallPolicyRequest(
    Guid FirewallDeviceId,
    string Name,
    string? Description,
    string Scope,
    string RuleType,
    string TargetJson,
    string Action,
    int Priority = 100,
    string? ScheduleWindow = null,
    DateTimeOffset? ExpiresAt = null);

public record FirewallPolicyDto(
    Guid Id,
    Guid FirewallDeviceId,
    string Name,
    string? Description,
    string Scope,
    string RuleType,
    string TargetJson,
    string Action,
    int Priority,
    bool IsEnabled,
    bool IsAppliedToGateway,
    DateTimeOffset? LastAppliedAt);

public record CreateBlockedDomainRequest(
    Guid FirewallDeviceId,
    string DomainOrPattern,
    string Category,
    bool IsWhitelist = false);

public record BlockedDomainDto(
    Guid Id,
    Guid FirewallDeviceId,
    string DomainOrPattern,
    string Category,
    bool IsWhitelist,
    bool IsEnabled);
