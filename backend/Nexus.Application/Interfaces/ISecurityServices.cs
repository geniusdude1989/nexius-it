namespace Nexus.Application.Interfaces;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string storedHash);
}

public interface ITokenService
{
    string GenerateAccessToken(Guid userId, string username, IEnumerable<string> roles);
    (string RawToken, string TokenHash) GenerateRefreshToken();
    string HashToken(string rawToken);
    string GenerateMfaChallengeToken(Guid userId);
    Guid? ValidateMfaChallengeToken(string token);
}

public interface IMfaService
{
    string GenerateBase32Secret();
    string BuildOtpAuthUri(string username, string issuer, string base32Secret);
    bool VerifyTotp(string base32Secret, string code);
}

public interface IAuditService
{
    Task RecordAsync(
        Guid? userId,
        string action,
        string entityType,
        string? entityId,
        string? ipAddress,
        object? details = null,
        CancellationToken ct = default);
}
