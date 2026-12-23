using Microsoft.Data.Sqlite;

namespace Nexus.Agent.Communication;

public sealed record BufferedPayload(long Id, string Endpoint, string PayloadJson, Guid BatchId, DateTimeOffset CreatedAtUtc);

public sealed class OfflineTelemetryBuffer
{
    private readonly string _connectionString;
    private readonly int _maxItems;
    private readonly SemaphoreSlim _lock = new(1, 1);

    public OfflineTelemetryBuffer(string? dbPath = null, int maxItems = 10_000)
    {
        var path = dbPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "NexusAgent",
            "buffer.db");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _connectionString = $"Data Source={path}";
        _maxItems = maxItems;
        InitializeSchema();
    }

    private void InitializeSchema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS telemetry_buffer (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                endpoint TEXT NOT NULL,
                payload_json TEXT NOT NULL,
                batch_id TEXT NOT NULL,
                created_at_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_buffer_created ON telemetry_buffer(id);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task EnqueueAsync(string endpoint, string payloadJson, Guid batchId, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await using var conn = new SqliteConnection(_connectionString);
            await conn.OpenAsync(ct);

            await using var insert = conn.CreateCommand();
            insert.CommandText = """
                INSERT INTO telemetry_buffer (endpoint, payload_json, batch_id, created_at_utc)
                VALUES ($endpoint, $payload, $batchId, $createdAt);
                """;
            insert.Parameters.AddWithValue("$endpoint", endpoint);
            insert.Parameters.AddWithValue("$payload", payloadJson);
            insert.Parameters.AddWithValue("$batchId", batchId.ToString("D"));
            insert.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O"));
            await insert.ExecuteNonQueryAsync(ct);

            // Enforce bounded ring buffer
            await using var prune = conn.CreateCommand();
            prune.CommandText = """
                DELETE FROM telemetry_buffer
                WHERE id NOT IN (
                    SELECT id FROM telemetry_buffer ORDER BY id DESC LIMIT $maxItems
                );
                """;
            prune.Parameters.AddWithValue("$maxItems", _maxItems);
            await prune.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<IReadOnlyList<BufferedPayload>> PeekBatchAsync(int limit = 25, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var results = new List<BufferedPayload>();
            await using var conn = new SqliteConnection(_connectionString);
            await conn.OpenAsync(ct);

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT id, endpoint, payload_json, batch_id, created_at_utc
                FROM telemetry_buffer
                ORDER BY id ASC
                LIMIT $limit;
                """;
            cmd.Parameters.AddWithValue("$limit", limit);

            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                results.Add(new BufferedPayload(
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    Guid.Parse(reader.GetString(3)),
                    DateTimeOffset.Parse(reader.GetString(4))));
            }
            return results;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task DeleteBatchAsync(IEnumerable<long> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;

        await _lock.WaitAsync(ct);
        try
        {
            await using var conn = new SqliteConnection(_connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DELETE FROM telemetry_buffer WHERE id IN ({string.Join(",", idList)});";
            await cmd.ExecuteNonQueryAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await using var conn = new SqliteConnection(_connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM telemetry_buffer;";
            var result = await cmd.ExecuteScalarAsync(ct);
            return Convert.ToInt32(result);
        }
        finally
        {
            _lock.Release();
        }
    }
}
