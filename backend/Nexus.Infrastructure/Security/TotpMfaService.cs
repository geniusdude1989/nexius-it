using System.Security.Cryptography;
using Nexus.Application.Interfaces;
using OtpNet;

namespace Nexus.Infrastructure.Security;

public sealed class TotpMfaService : IMfaService
{
    public string GenerateBase32Secret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        return Base32Encoding.ToString(bytes);
    }

    public string BuildOtpAuthUri(string username, string issuer, string base32Secret)
    {
        var encodedIssuer = Uri.EscapeDataString(issuer);
        var encodedUser = Uri.EscapeDataString(username);
        return $"otpauth://totp/{encodedIssuer}:{encodedUser}?secret={base32Secret}&issuer={encodedIssuer}&digits=6&period=30";
    }

    public bool VerifyTotp(string base32Secret, string code)
    {
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        try
        {
            var secretBytes = Base32Encoding.ToBytes(base32Secret);
            var totp = new Totp(secretBytes);
            return totp.VerifyTotp(code.Trim(), out _, new VerificationWindow(previous: 1, future: 1));
        }
        catch
        {
            return false;
        }
    }
}
