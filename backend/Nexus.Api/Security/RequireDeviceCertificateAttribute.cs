using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Security;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireDeviceCertificateAttribute : Attribute, IAsyncAuthorizationFilter
{
    public const string DeviceIdItemKey = "Nexus.AuthenticatedDeviceId";

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<NexusDbContext>();
        var now = DateTimeOffset.UtcNow;

        // 1. Direct TLS mTLS or IIS ARR client certificate
        var cert = await GetClientCertificateAsync(context.HttpContext);
        if (cert is not null)
        {
            if (cert.NotAfter.ToUniversalTime() <= now || cert.NotBefore.ToUniversalTime() > now)
            {
                context.Result = new UnauthorizedObjectResult(new { message = "Device certificate is expired or not yet valid." });
                return;
            }

            var record = await db.DeviceCertificates
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Thumbprint == cert.Thumbprint && !c.IsRevoked && c.ExpiresAt > now);

            if (record is null)
            {
                context.Result = new UnauthorizedObjectResult(new { message = "Device certificate is unrecognized or revoked." });
                return;
            }

            context.HttpContext.Items[DeviceIdItemKey] = record.DeviceId;
            return;
        }

        // 2. ECDSA Proof-of-Possession headers (for reverse proxies / Cloudflare Tunnel where TLS terminates at edge)
        if (TryReadPopHeaders(context.HttpContext.Request, out var deviceId, out var thumbprint, out var timestamp, out var signatureBytes))
        {
            var unixNow = now.ToUnixTimeSeconds();
            if (Math.Abs(unixNow - timestamp) > 300)
            {
                context.Result = new UnauthorizedObjectResult(new { message = "Device signature timestamp expired." });
                return;
            }

            var record = await db.DeviceCertificates
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.DeviceId == deviceId && c.Thumbprint == thumbprint && !c.IsRevoked && c.ExpiresAt > now);

            if (record is null || string.IsNullOrWhiteSpace(record.PublicKeyPem))
            {
                context.Result = new UnauthorizedObjectResult(new { message = "Device certificate is unrecognized or revoked." });
                return;
            }

            var signedMessage = Encoding.UTF8.GetBytes($"{deviceId:D}|{timestamp}|{context.HttpContext.Request.Method}|{context.HttpContext.Request.Path}");
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(record.PublicKeyPem);
            if (!ecdsa.VerifyData(signedMessage, signatureBytes, HashAlgorithmName.SHA256))
            {
                context.Result = new UnauthorizedObjectResult(new { message = "Invalid device signature." });
                return;
            }

            context.HttpContext.Items[DeviceIdItemKey] = record.DeviceId;
            return;
        }

        context.Result = new UnauthorizedObjectResult(new { message = "Client device certificate or signed PoP header is required." });
    }

    private static bool TryReadPopHeaders(
        HttpRequest req,
        out Guid deviceId,
        out string thumbprint,
        out long timestamp,
        out byte[] signatureBytes)
    {
        deviceId = Guid.Empty;
        thumbprint = string.Empty;
        timestamp = 0;
        signatureBytes = Array.Empty<byte>();

        if (!req.Headers.TryGetValue("X-Nexus-Device-Id", out var devStr) || !Guid.TryParse(devStr, out deviceId)) return false;
        if (!req.Headers.TryGetValue("X-Nexus-Cert-Thumbprint", out var tp) || string.IsNullOrWhiteSpace(tp)) return false;
        if (!req.Headers.TryGetValue("X-Nexus-Timestamp", out var tsStr) || !long.TryParse(tsStr, out timestamp)) return false;
        if (!req.Headers.TryGetValue("X-Nexus-Signature", out var sigStr) || string.IsNullOrWhiteSpace(sigStr)) return false;

        try
        {
            thumbprint = tp.ToString().Trim();
            signatureBytes = Convert.FromBase64String(sigStr.ToString().Trim());
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<X509Certificate2?> GetClientCertificateAsync(HttpContext httpContext)
    {
        var cert = await httpContext.Connection.GetClientCertificateAsync();
        if (cert is not null) return cert;

        if (httpContext.Request.Headers.TryGetValue("X-ARR-ClientCert", out var headerVal) &&
            !string.IsNullOrWhiteSpace(headerVal))
        {
            try
            {
                var bytes = Convert.FromBase64String(headerVal.ToString());
                return new X509Certificate2(bytes);
            }
            catch
            {
                return null;
            }
        }

        return null;
    }
}
