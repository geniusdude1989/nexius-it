using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Nexus.Infrastructure.Security;

namespace Nexus.Tests;

public class InternalCaTests
{
    [Fact]
    public void SignDeviceCsr_IssuesValidClientAuthCertificateChainedToCa()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "nexus-ca-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Security:CaStoragePath"] = tempDir,
                    ["Security:CaKeyPassword"] = "UnitTestCaPass!123"
                })
                .Build();

            using var ca = new InternalCaService(config);
            var caCert = X509Certificate2.CreateFromPem(ca.GetCaCertificatePem());

            using var deviceKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var csr = new CertificateRequest("CN=temp", deviceKey, HashAlgorithmName.SHA256);
            var csrPem = csr.CreateSigningRequestPem();

            var deviceId = Guid.NewGuid();
            var (signedCert, certPem) = ca.SignDeviceCsr(csrPem, deviceId, TimeSpan.FromDays(365));

            using (signedCert)
            using (caCert)
            {
                Assert.Contains($"CN=nexus-device-{deviceId:N}", signedCert.Subject);
                Assert.False(string.IsNullOrWhiteSpace(certPem));

                using var chain = new X509Chain();
                chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
                chain.ChainPolicy.CustomTrustStore.Add(caCert);

                Assert.True(chain.Build(signedCert));
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
