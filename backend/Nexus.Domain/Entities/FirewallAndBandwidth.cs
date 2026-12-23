namespace Nexus.Domain.Entities;

public class FirewallDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Platform { get; set; } = "OPNsense";
    public string ManagementUrl { get; set; } = string.Empty;
    public string ApiKeyEncrypted { get; set; } = string.Empty;
    public string ApiSecretEncrypted { get; set; } = string.Empty;
    public bool VerifyTlsCertificate { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public string? LastSnapshotJson { get; set; }
    public DateTimeOffset? LastSyncAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Branch Branch { get; set; } = null!;
}

public class DeviceQuota
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public long? DailyLimitBytes { get; set; }
    public long? WeeklyLimitBytes { get; set; }
    public long? MonthlyLimitBytes { get; set; }
    public long? SpeedLimitKbps { get; set; }
    public int WarningThresholdPercent { get; set; } = 80;
    public int CriticalThresholdPercent { get; set; } = 95;
    public string ExceededAction { get; set; } = "Warn"; // Warn, Throttle, Block
    public bool IsExempt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Device Device { get; set; } = null!;
}

public class TrafficUsage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BranchId { get; set; }
    public Guid? DeviceId { get; set; }
    public string SourceIp { get; set; } = string.Empty;
    public string? TrafficCategory { get; set; }
    public long BytesDownloaded { get; set; }
    public long BytesUploaded { get; set; }
    public DateOnly UsageDate { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
