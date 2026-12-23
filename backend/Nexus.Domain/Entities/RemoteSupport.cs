namespace Nexus.Domain.Entities;

public class RemoteSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public Guid TechnicianUserId { get; set; }
    public string Status { get; set; } = "Active"; // Active, Ended, Rejected
    public string? Reason { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EndedAt { get; set; }

    public Device Device { get; set; } = null!;
    public User TechnicianUser { get; set; } = null!;
    public ICollection<RemoteSessionEvent> Events { get; set; } = new List<RemoteSessionEvent>();
    public ICollection<RemoteFileTransfer> FileTransfers { get; set; } = new List<RemoteFileTransfer>();
}

public class RemoteSessionEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RemoteSessionId { get; set; }
    public string EventType { get; set; } = string.Empty; // POWERSHELL, PROCESS_STOP, SERVICE_CTRL, RESTART, SCREEN_VIEW
    public string? CommandOrTarget { get; set; }
    public string? OutputSummary { get; set; }
    public int? ExitCode { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;

    public RemoteSession RemoteSession { get; set; } = null!;
}

public class RemoteFileTransfer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RemoteSessionId { get; set; }
    public string Direction { get; set; } = "Upload"; // Upload, Download
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? Sha256Hash { get; set; }
    public DateTimeOffset TransferredAt { get; set; } = DateTimeOffset.UtcNow;

    public RemoteSession RemoteSession { get; set; } = null!;
}
