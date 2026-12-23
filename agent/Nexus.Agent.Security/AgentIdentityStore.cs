using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace Nexus.Agent.Security;

public sealed class AgentIdentityState
{
    public Guid DeviceId { get; set; }
    public string ServerUrl { get; set; } = string.Empty;
    public string CaCertificatePem { get; set; } = string.Empty;
    public int HeartbeatIntervalSeconds { get; set; } = 30;
    public int MetricsIntervalSeconds { get; set; } = 60;
    public int InventoryIntervalHours { get; set; } = 24;
}

public sealed class AgentIdentityStore
{
    private readonly string _baseDir;
    private readonly string _statePath;
    private readonly string _pfxPath;

    public AgentIdentityStore(string? baseDirectory = null)
    {
        _baseDir = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "NexusAgent");
        Directory.CreateDirectory(_baseDir);
        _statePath = Path.Combine(_baseDir, "identity.json");
        _pfxPath = Path.Combine(_baseDir, "device.pfx.dpapi");
    }

    public bool IsEnrolled => File.Exists(_statePath) && File.Exists(_pfxPath);

    public (ECDsa PrivateKey, string CsrPem) CreateKeyPairAndCsr(string hostname)
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = new CertificateRequest($"CN={hostname}", key, HashAlgorithmName.SHA256);
        var csrPem = req.CreateSigningRequestPem();
        return (key, csrPem);
    }

    [SupportedOSPlatform("windows")]
    public void SaveEnrollment(AgentIdentityState state, string signedCertPem, ECDsa privateKey)
    {
        using var publicCert = X509Certificate2.CreateFromPem(signedCertPem);
        using var certWithKey = publicCert.CopyWithPrivateKey(privateKey);
        var pfxBytes = certWithKey.Export(X509ContentType.Pfx);
        var protectedBytes = ProtectedData.Protect(pfxBytes, null, DataProtectionScope.LocalMachine);
        File.WriteAllBytes(_pfxPath, protectedBytes);

        var json = JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(_statePath, json);
    }

    public AgentIdentityState? LoadState()
    {
        if (!File.Exists(_statePath)) return null;
        var json = File.ReadAllText(_statePath);
        return JsonSerializer.Deserialize<AgentIdentityState>(json);
    }

    [SupportedOSPlatform("windows")]
    public X509Certificate2? LoadClientCertificate()
    {
        if (!File.Exists(_pfxPath)) return null;
        var protectedBytes = File.ReadAllBytes(_pfxPath);
        var pfxBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.LocalMachine);
        return new X509Certificate2(pfxBytes);
    }
}
