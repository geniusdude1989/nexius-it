namespace Nexus.Application.DTOs;

public record CreateEnrollmentTokenRequest(
    Guid BranchId,
    string? Description,
    int MaxUses = 1,
    int ExpiresInHours = 24);

public record CreateEnrollmentTokenResponse(
    Guid Id,
    string RawToken,
    Guid BranchId,
    int MaxUses,
    DateTimeOffset ExpiresAt);

public record AgentEnrollRequest(
    string EnrollmentToken,
    string CsrPem,
    string HardwareFingerprintHash,
    string Hostname,
    string? PrimaryIpAddress,
    string? PrimaryMacAddress,
    string? AgentVersion);

public record AgentPolicyDto(
    int HeartbeatIntervalSeconds,
    int MetricsIntervalSeconds,
    int InventoryIntervalHours);

public record AgentEnrollResponse(
    Guid DeviceId,
    string CertificatePem,
    string CaCertificatePem,
    DateTimeOffset ExpiresAt,
    AgentPolicyDto Policy);
