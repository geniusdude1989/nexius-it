using System.Security.Cryptography.X509Certificates;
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
        var cert = await GetClientCertificateAsync(context.HttpContext);
        if (cert is null)
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Client device certificate is required." });
            return;
        }

        var now = DateTimeOffset.UtcNow;
        if (cert.NotAfter.ToUniversalTime() <= now || cert.NotBefore.ToUniversalTime() > now)
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Device certificate is expired or not yet valid." });
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<NexusDbContext>();
        var record = await db.DeviceCertificates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Thumbprint == cert.Thumbprint && !c.IsRevoked && c.ExpiresAt > now);

        if (record is null)
        {
            context.Result = new UnauthorizedObjectResult(new { message = "Device certificate is unrecognized or revoked." });
            return;
        }

        context.HttpContext.Items[DeviceIdItemKey] = record.DeviceId;
    }

    private static async Task<X509Certificate2?> GetClientCertificateAsync(HttpContext httpContext)
    {
        var cert = await httpContext.Connection.GetClientCertificateAsync();
        if (cert is not null) return cert;

        // Support IIS / YARP forwarded client certificate header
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
