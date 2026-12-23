namespace Nexus.Domain.Entities;

public class FirewallPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FirewallDeviceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Scope { get; set; } = "Branch"; // Branch, Subnet, Device, Vlan
    public string RuleType { get; set; } = "FIREWALL_RULE"; // FIREWALL_RULE, DNS_CATEGORY, STREAMING_LIMIT, DOWNLOAD_LIMIT, THROTTLE
    public string TargetJson { get; set; } = "{}";
    public string Action { get; set; } = "Block"; // Allow, Block, Throttle
    public int Priority { get; set; } = 100;
    public string? ScheduleWindow { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool IsAppliedToGateway { get; set; }
    public DateTimeOffset? LastAppliedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public FirewallDevice FirewallDevice { get; set; } = null!;
    public ICollection<FirewallPolicyHistory> History { get; set; } = new List<FirewallPolicyHistory>();
}

public class FirewallPolicyHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FirewallPolicyId { get; set; }
    public int Version { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public string ChangeAction { get; set; } = "CREATED";
    public Guid? ChangedByUserId { get; set; }
    public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow;

    public FirewallPolicy FirewallPolicy { get; set; } = null!;
}

public class BlockedDomain
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FirewallDeviceId { get; set; }
    public string DomainOrPattern { get; set; } = string.Empty;
    public string Category { get; set; } = "Malicious";
    public bool IsWhitelist { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public FirewallDevice FirewallDevice { get; set; } = null!;
}
