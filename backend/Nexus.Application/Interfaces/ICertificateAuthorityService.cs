using System.Security.Cryptography.X509Certificates;

namespace Nexus.Application.Interfaces;

public interface ICertificateAuthorityService
{
    string GetCaCertificatePem();
    (X509Certificate2 SignedCertificate, string CertificatePem) SignDeviceCsr(
        string csrPem,
        Guid deviceId,
        TimeSpan validity);
}
