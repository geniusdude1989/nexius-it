using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Nexus.Application.Interfaces;

namespace Nexus.Infrastructure.Security;

public sealed class InternalCaService : ICertificateAuthorityService, IDisposable
{
    private static readonly Oid ClientAuthOid = new("1.3.6.1.5.5.7.3.2");
    private readonly X509Certificate2 _caCertificate;
    private readonly string _caCertPem;

    public InternalCaService(IConfiguration configuration)
    {
        var storageDir = configuration["Security:CaStoragePath"]
            ?? Path.Combine(AppContext.BaseDirectory, "ca-store");
        Directory.CreateDirectory(storageDir);

        var pfxPath = Path.Combine(storageDir, "nexus-root-ca.pfx");
        var password = configuration["Security:CaKeyPassword"] ?? "NexusInternalCaDevPass!2026";

        if (File.Exists(pfxPath))
        {
            _caCertificate = new X509Certificate2(pfxPath, password, X509KeyStorageFlags.Exportable);
        }
        else
        {
            _caCertificate = CreateSelfSignedRootCa();
            var pfxBytes = _caCertificate.Export(X509ContentType.Pfx, password);
            File.WriteAllBytes(pfxPath, pfxBytes);
        }

        _caCertPem = _caCertificate.ExportCertificatePem();
    }

    public string GetCaCertificatePem() => _caCertPem;

    public (X509Certificate2 SignedCertificate, string CertificatePem) SignDeviceCsr(
        string csrPem,
        Guid deviceId,
        TimeSpan validity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(csrPem);

        var request = CertificateRequest.LoadSigningRequestPem(
            csrPem,
            HashAlgorithmName.SHA256,
            CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions);

        var subject = new X500DistinguishedName($"CN=nexus-device-{deviceId:N}, O=NEXUS IT Manager");
        var sanBuilder = new SubjectAlternativeNameBuilder();
        sanBuilder.AddUri(new Uri($"urn:nexus:device:{deviceId:D}"));

        var signedRequest = request.PublicKey.Oid.Value switch
        {
            "1.2.840.10045.2.1" => new CertificateRequest(subject, request.PublicKey.GetECDsaPublicKey()!, HashAlgorithmName.SHA256),
            "1.2.840.113549.1.1.1" => new CertificateRequest(subject, request.PublicKey.GetRSAPublicKey()!, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1),
            _ => throw new InvalidOperationException("Unsupported CSR public key algorithm. Use ECDSA P-256 or RSA.")
        };

        signedRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        signedRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        signedRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { ClientAuthOid }, true));
        signedRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(signedRequest.PublicKey, false));
        signedRequest.CertificateExtensions.Add(sanBuilder.Build());

        var serial = RandomNumberGenerator.GetBytes(16);
        serial[0] &= 0x7F; // positive ASN.1 integer

        var notBefore = DateTimeOffset.UtcNow.AddMinutes(-5);
        var notAfter = DateTimeOffset.UtcNow.Add(validity);

        var signedCert = signedRequest.Create(_caCertificate, notBefore, notAfter, serial);
        var certPem = signedCert.ExportCertificatePem();
        return (signedCert, certPem);
    }

    private static X509Certificate2 CreateSelfSignedRootCa()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = new CertificateRequest(
            "CN=NEXUS Internal Root CA, O=NEXUS IT Manager",
            ecdsa,
            HashAlgorithmName.SHA256);

        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 1, true));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        req.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(req.PublicKey, false));

        var now = DateTimeOffset.UtcNow;
        return req.CreateSelfSigned(now.AddMinutes(-5), now.AddYears(10));
    }

    public void Dispose() => _caCertificate.Dispose();
}
