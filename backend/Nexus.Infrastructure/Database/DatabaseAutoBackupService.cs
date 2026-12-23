using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Nexus.Infrastructure.Database;

public sealed class DatabaseAutoBackupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<DatabaseAutoBackupService> _logger;

    public DatabaseAutoBackupService(
        IServiceScopeFactory scopeFactory,
        IConfiguration config,
        ILogger<DatabaseAutoBackupService> logger)
    {
        _scopeFactory = scopeFactory;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalHours = _config.GetValue<int?>("Database:AutoBackupIntervalHours") ?? 24;
        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var dbAdmin = scope.ServiceProvider.GetRequiredService<DatabaseAdminService>();
                var result = await dbAdmin.RunSafeBackupAsync(stoppingToken);
                _logger.LogInformation("Scheduled auto-backup finished: {Status} ({Path})", result.Status, result.FilePath);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Scheduled auto-backup error.");
            }

            await Task.Delay(TimeSpan.FromHours(Math.Max(1, intervalHours)), stoppingToken);
        }
    }
}
