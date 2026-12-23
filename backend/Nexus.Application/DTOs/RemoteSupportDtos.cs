namespace Nexus.Application.DTOs;

public record StartRemoteSessionRequest(Guid DeviceId, string? Reason);

public record RemoteSessionDto(
    Guid Id,
    Guid DeviceId,
    string Hostname,
    Guid TechnicianUserId,
    string TechnicianUsername,
    string Status,
    string? Reason,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt);

public record RemoteSessionEventDto(
    Guid Id,
    Guid RemoteSessionId,
    string EventType,
    string? CommandOrTarget,
    string? OutputSummary,
    int? ExitCode,
    DateTimeOffset OccurredAt);

public record RemoteFileTransferDto(
    Guid Id,
    Guid RemoteSessionId,
    string Direction,
    string FileName,
    long FileSizeBytes,
    string? Sha256Hash,
    DateTimeOffset TransferredAt);

public record RecordRemoteActionRequest(
    string EventType,
    string? CommandOrTarget,
    string? OutputSummary,
    int? ExitCode);
