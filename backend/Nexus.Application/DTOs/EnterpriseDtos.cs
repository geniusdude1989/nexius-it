using Nexus.Domain.Enums;

namespace Nexus.Application.DTOs;

public record CreateIncidentRequest(Guid? DeviceId, Guid? AlertId, string Title, string? Description, AlertSeverity Severity);
public record ResolveIncidentRequest(string ResolutionNotes);
public record AddIncidentCommentRequest(string Body);

public record IncidentDto(
    Guid Id,
    Guid? DeviceId,
    string? Hostname,
    string Title,
    string? Description,
    AlertSeverity Severity,
    string Status,
    string? ResolutionNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public record CreateMaintenanceRequest(
    Guid DeviceId,
    string MaintenanceType,
    string Title,
    string? Notes,
    DateTimeOffset ScheduledFor);

public record MaintenanceDto(
    Guid Id,
    Guid DeviceId,
    string Hostname,
    string MaintenanceType,
    string Title,
    string? Notes,
    string Status,
    DateTimeOffset ScheduledFor,
    DateTimeOffset? CompletedAt,
    bool IsOverdue);

public record UpsertSettingRequest(string Key, string Value);
