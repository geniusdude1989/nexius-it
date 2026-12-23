using Microsoft.Extensions.Options;
using Nexus.Infrastructure.Security;
using OtpNet;

namespace Nexus.Tests;

public class SecurityTests
{
    [Fact]
    public void Argon2PasswordHasher_HashesAndVerifiesCorrectly()
    {
        var hasher = new Argon2PasswordHasher();
        const string password = "Enterprise!Nexus#2026";

        var hash1 = hasher.HashPassword(password);
        var hash2 = hasher.HashPassword(password);

        Assert.NotEqual(hash1, hash2);
        Assert.True(hasher.VerifyPassword(password, hash1));
        Assert.True(hasher.VerifyPassword(password, hash2));
        Assert.False(hasher.VerifyPassword("WrongPassword", hash1));
    }

    [Fact]
    public void TotpMfaService_VerifiesValidCodeAndRejectsInvalid()
    {
        var mfa = new TotpMfaService();
        var secret = mfa.GenerateBase32Secret();
        var uri = mfa.BuildOtpAuthUri("admin", "NEXUS IT Manager", secret);

        Assert.StartsWith("otpauth://totp/", uri);

        var totp = new Totp(Base32Encoding.ToBytes(secret));
        var validCode = totp.ComputeTotp();

        Assert.True(mfa.VerifyTotp(secret, validCode));
        Assert.False(mfa.VerifyTotp(secret, "000000"));
    }

    [Fact]
    public void TokenService_GeneratesAndValidatesMfaChallengeAndRefreshTokens()
    {
        var opts = Options.Create(new JwtOptions
        {
            Issuer = "Nexus.Api",
            Audience = "Nexus.Dashboard",
            SigningKey = "TestSigningKey_MustBeAtLeast32BytesLongForHmacSha256!",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });

        var svc = new TokenService(opts);
        var userId = Guid.NewGuid();

        var access = svc.GenerateAccessToken(userId, "admin", new[] { "SUPER_ADMINISTRATOR" });
        Assert.False(string.IsNullOrWhiteSpace(access));

        var (rawRefresh, refreshHash) = svc.GenerateRefreshToken();
        Assert.Equal(refreshHash, svc.HashToken(rawRefresh));

        var challenge = svc.GenerateMfaChallengeToken(userId);
        Assert.Equal(userId, svc.ValidateMfaChallengeToken(challenge));
        Assert.Null(svc.ValidateMfaChallengeToken(access)); // access token must not pass as MFA challenge
    }
}
