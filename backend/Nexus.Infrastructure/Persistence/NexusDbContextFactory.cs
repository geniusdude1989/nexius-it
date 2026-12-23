using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Nexus.Infrastructure.Persistence;

public class NexusDbContextFactory : IDesignTimeDbContextFactory<NexusDbContext>
{
    public NexusDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NexusDbContext>();
        var connectionString = Environment.GetEnvironmentVariable("NEXUS_DB_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=nexus_it;Username=postgres;Password=postgres";

        optionsBuilder.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.MigrationsAssembly(typeof(NexusDbContext).Assembly.FullName);
        });

        return new NexusDbContext(optionsBuilder.Options);
    }
}
