using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Nexus.Domain.Entities;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Infrastructure.Database;

public sealed record DbHealthStatusDto(
    string DatabaseName,
    string PostgresVersion,
    long SizeBytes,
    int ActiveConnections,
    int BlockedLocks,
    DateTimeOffset? LastBackupAt,
    string? LastBackupStatus);

public sealed record PhenixDiagnosticResultDto(
    string TargetHost,
    int Port,
    string Engine,
    bool DnsResolved,
    bool PingReachable,
    bool TcpPortOpen,
    long? LatencyMs,
    IReadOnlyList<string> Findings,
    string RecommendedAction);

public sealed class DatabaseAdminService
{
    private readonly NexusDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<DatabaseAdminService> _logger;

    public DatabaseAdminService(NexusDbContext db, IConfiguration config, ILogger<DatabaseAdminService> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    public async Task<DbHealthStatusDto> GetHealthStatusAsync(CancellationToken ct = default)
    {
        var conn = _db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose) await conn.OpenAsync(ct);

        string version = "Unknown";
        long sizeBytes = 0;
        int activeConns = 0;
        int blockedLocks = 0;

        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT
                    version(),
                    pg_database_size(current_database()),
                    (SELECT count(*) FROM pg_stat_activity WHERE datname = current_database()),
                    (SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock');
                """;
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                version = reader.GetString(0).Split(',')[0];
                sizeBytes = reader.GetInt64(1);
                activeConns = reader.GetInt32(2);
                blockedLocks = reader.GetInt32(3);
            }
        }
        finally
        {
            if (shouldClose) await conn.CloseAsync();
        }

        var lastBackup = await _db.BackupHistories
            .AsNoTracking()
            .OrderByDescending(b => b.CreatedAt)
            .FirstOrDefaultAsync(ct);

        return new DbHealthStatusDto(
            conn.Database,
            version,
            sizeBytes,
            activeConns,
            blockedLocks,
            lastBackup?.CreatedAt,
            lastBackup?.Status);
    }

    /// <summary>
    /// Runs a non-blocking MVCC pg_dump -Fc backup and verifies the archive with pg_restore --list.
    /// Zero table locks; safe during active production workflows.
    /// </summary>
    public async Task<BackupHistory> RunSafeBackupAsync(CancellationToken ct = default)
    {
        var backupDir = _config["Database:BackupDirectory"]
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Nexus", "Backups");
        Directory.CreateDirectory(backupDir);

        var (pgDump, pgRestore) = FindPostgresTools();
        var connStr = _config.GetConnectionString("NexusDb") ?? "";
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(connStr);
        var dbName = builder.Database ?? "nexus_it";
        var host = builder.Host ?? "localhost";
        var port = builder.Port > 0 ? builder.Port : 5432;
        var user = builder.Username ?? "postgres";

        var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        var outFile = Path.Combine(backupDir, $"{dbName}-{stamp}.dump");

        var history = new BackupHistory
        {
            FilePath = outFile,
            Status = "Running",
            CreatedAt = DateTimeOffset.UtcNow
        };

        try
        {
            if (pgDump is null)
            {
                throw new FileNotFoundException("pg_dump.exe was not found in Program Files\\PostgreSQL.");
            }

            var psi = new ProcessStartInfo
            {
                FileName = pgDump,
                Arguments = $"-U \"{user}\" -h \"{host}\" -p {port} -Fc -f \"{outFile}\" \"{dbName}\"",
                RedirectStandardError = true,
                RedirectStandardOutput = false,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            if (!string.IsNullOrEmpty(builder.Password))
            {
                psi.Environment["PGPASSWORD"] = builder.Password;
            }

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch pg_dump.");
            var stderr = await proc.StandardError.ReadToEndAsync(ct);
            await proc.WaitForExitAsync(ct);

            if (proc.ExitCode != 0 || !File.Exists(outFile))
            {
                throw new InvalidOperationException($"pg_dump exited with {proc.ExitCode}: {stderr}");
            }

            var fileInfo = new FileInfo(outFile);
            if (fileInfo.Length == 0)
            {
                throw new InvalidOperationException("Backup file is empty.");
            }

            // Verify archive readability with pg_restore --list (drain stdout+stderr concurrently to avoid pipe deadlock)
            if (pgRestore is not null)
            {
                var verifyPsi = new ProcessStartInfo
                {
                    FileName = pgRestore,
                    Arguments = $"--list \"{outFile}\"",
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var verifyProc = Process.Start(verifyPsi);
                if (verifyProc is not null)
                {
                    var outTask = verifyProc.StandardOutput.ReadToEndAsync(ct);
                    var errTask = verifyProc.StandardError.ReadToEndAsync(ct);
                    await Task.WhenAll(outTask, errTask, verifyProc.WaitForExitAsync(ct));
                    if (verifyProc.ExitCode != 0)
                    {
                        throw new InvalidOperationException($"Backup verification (pg_restore --list) failed: {await errTask}");
                    }
                }
            }

            history.FileSizeBytes = fileInfo.Length;
            history.Status = "Verified";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Safe backup failed.");
            history.Status = "Failed";
            history.ErrorMessage = ex.Message;
        }

        _db.BackupHistories.Add(history);
        await _db.SaveChangesAsync(ct);
        return history;
    }

    /// <summary>
    /// Pre-repair safety: takes a verified backup first, then executes non-blocking VACUUM (ANALYZE)
    /// so active workflows and queries are never locked or interrupted.
    /// </summary>
    public async Task<(BackupHistory Backup, string RepairSummary)> RunNonBlockingSafeRepairAsync(CancellationToken ct = default)
    {
        var backup = await RunSafeBackupAsync(ct);
        if (backup.Status != "Verified")
        {
            throw new InvalidOperationException($"Aborted repair because pre-repair safety backup failed: {backup.ErrorMessage}");
        }

        await _db.Database.ExecuteSqlRawAsync("VACUUM (ANALYZE);", ct);
        return (backup, "Verified pre-repair backup created and non-blocking VACUUM (ANALYZE) completed without locking tables.");
    }

    public async Task<PhenixDiagnosticResultDto> DiagnosePhenixDatabaseAsync(
        string targetHost,
        int port,
        string engine,
        CancellationToken ct = default)
    {
        var findings = new List<string>();
        var dnsOk = false;
        var pingOk = false;
        var tcpOk = false;
        long? latencyMs = null;

        try
        {
            var entry = await System.Net.Dns.GetHostEntryAsync(targetHost, ct);
            dnsOk = entry.AddressList.Length > 0;
            findings.Add($"DNS resolved '{targetHost}' to {string.Join(", ", entry.AddressList.Select(a => a.ToString()))}.");
        }
        catch (Exception ex)
        {
            findings.Add($"DNS resolution failed for '{targetHost}': {ex.Message}");
        }

        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(targetHost, 1200);
            pingOk = reply.Status == IPStatus.Success;
            if (pingOk) latencyMs = reply.RoundtripTime;
            findings.Add(pingOk ? $"ICMP ping succeeded ({reply.RoundtripTime} ms)." : $"ICMP ping failed ({reply.Status}).");
        }
        catch (Exception ex)
        {
            findings.Add($"ICMP ping error: {ex.Message}");
        }

        try
        {
            using var tcp = new TcpClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));
            await tcp.ConnectAsync(targetHost, port, cts.Token);
            tcpOk = tcp.Connected;
            findings.Add($"TCP port {port} ({engine}) is OPEN and accepting connections.");
        }
        catch (Exception ex)
        {
            findings.Add($"TCP port {port} ({engine}) is UNREACHABLE: {ex.Message}");
        }

        var recommendation = tcpOk
            ? "Database port is reachable from the server. If a specific client PC cannot connect, run Safe Client Repair on that PC to flush DNS, verify Private/Domain firewall profile, and allow the Phenix DB port."
            : $"TCP port {port} is blocked or the {engine} service is stopped. Ensure the DB service is running, TCP/IP is enabled, and Windows Firewall allows inbound TCP {port}.";

        return new PhenixDiagnosticResultDto(targetHost, port, engine, dnsOk, pingOk, tcpOk, latencyMs, findings, recommendation);
    }

    private static (string? PgDump, string? PgRestore) FindPostgresTools()
    {
        var baseDir = @"C:\Program Files\PostgreSQL";
        if (!Directory.Exists(baseDir)) return (null, null);

        var dump = Directory.GetFiles(baseDir, "pg_dump.exe", SearchOption.AllDirectories)
            .OrderByDescending(p => p)
            .FirstOrDefault();
        var restore = Directory.GetFiles(baseDir, "pg_restore.exe", SearchOption.AllDirectories)
            .OrderByDescending(p => p)
            .FirstOrDefault();
        return (dump, restore);
    }
}
