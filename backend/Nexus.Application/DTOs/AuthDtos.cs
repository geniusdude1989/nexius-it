namespace Nexus.Application.DTOs;

public record LoginRequest(string Username, string Password);

public record LoginResponse(
    bool RequiresMfa,
    string? MfaChallengeToken,
    string? AccessToken,
    string? RefreshToken,
    DateTimeOffset? ExpiresAt,
    UserSummaryDto? User);

public record MfaVerifyRequest(string MfaChallengeToken, string Code);

public record MfaSetupResponse(string Base32Secret, string OtpAuthUri);

public record MfaConfirmRequest(string Code);

public record RefreshTokenRequest(string RefreshToken);

public record UserSummaryDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    bool MfaEnabled,
    bool IsActive,
    DateTimeOffset? LastLoginAt,
    IReadOnlyList<string> Roles);

public record CreateUserRequest(
    string Username,
    string Email,
    string FullName,
    string Password,
    IReadOnlyList<string> Roles);

public record UpdateUserRolesRequest(IReadOnlyList<string> Roles);

public record BranchDto(
    Guid Id,
    Guid OrganizationId,
    string Name,
    string Code,
    string? TimeZone,
    string? Address,
    bool IsActive);

public record CreateBranchRequest(
    Guid OrganizationId,
    string Name,
    string Code,
    string? TimeZone,
    string? Address);
