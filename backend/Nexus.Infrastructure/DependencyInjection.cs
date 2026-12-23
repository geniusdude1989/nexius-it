using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nexus.Application.Interfaces;
using Nexus.Infrastructure.Persistence;
using Nexus.Infrastructure.Security;

namespace Nexus.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNexusInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("NexusDb")
            ?? throw new InvalidOperationException("ConnectionStrings:NexusDb is not configured.");

        services.AddDbContext<NexusDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsAssembly(typeof(NexusDbContext).Assembly.FullName)));

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddSingleton<IMfaService, TotpMfaService>();
        services.AddSingleton<ICertificateAuthorityService, InternalCaService>();
        services.AddScoped<IAuditService, AuditService>();
        services.AddScoped<Monitoring.AlertEvaluatorService>();
        services.AddScoped<Network.NetworkDiscoveryEngine>();
        services.AddSingleton<Gateway.OpnsenseGatewayClient>();
        services.AddScoped<Database.DatabaseAdminService>();

        return services;
    }
}
