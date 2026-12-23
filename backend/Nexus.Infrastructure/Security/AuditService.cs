using System.Text.Json;
using Nexus.Application.Interfaces;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Security;

public sealed class AuditService : IAuditService
{
    private readonly NexusDbContext _db;

    public AuditService(NexusDbContext db)
    {
        _db = db;
    }

    public async Task RecordAsync(
        Guid? userId,
        string action,
        string entityType,
        string? entityId,
        string? ipAddress,
        object? details = null,
        CancellationToken ct = default)
    {
        var entry = new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            IpAddress = ipAddress,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details),
            OccurredAt = DateTimeOffset.UtcNow
        };

        _db.AuditLogs.Add(entry);
        await _db.SaveChangesAsync(ct);
    }
}
