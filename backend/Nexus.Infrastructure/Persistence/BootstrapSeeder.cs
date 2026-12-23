using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nexus.Application.Interfaces;
using Nexus.Application.Security;
using Nexus.Domain.Entities;

namespace Nexus.Infrastructure.Persistence;

public static class BootstrapSeeder
{
    public static async Task EnsureSeededAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NexusDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        if (!await db.Organizations.AnyAsync())
        {
            var org = new Organization
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name = "Default Organization",
                Domain = "corp.local"
            };
            db.Organizations.Add(org);
            db.Branches.Add(new Branch
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                OrganizationId = org.Id,
                Name = "Headquarters",
                Code = "HQ",
                TimeZone = "UTC",
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        foreach (var roleName in NexusRoles.All)
        {
            if (!await db.Roles.AnyAsync(r => r.Name == roleName))
            {
                db.Roles.Add(new Role { Name = roleName, Description = roleName });
            }
        }
        await db.SaveChangesAsync();

        if (!await db.Users.AnyAsync())
        {
            var password = Environment.GetEnvironmentVariable("NEXUS_BOOTSTRAP_ADMIN_PASSWORD") ?? "NexusAdmin!2026";
            var superAdminRole = await db.Roles.FirstAsync(r => r.Name == NexusRoles.SuperAdministrator);

            var admin = new User
            {
                Username = "admin",
                Email = "admin@corp.local",
                FullName = "NEXUS Super Administrator",
                PasswordHash = hasher.HashPassword(password),
                IsActive = true
            };
            admin.UserRoles.Add(new UserRole { UserId = admin.Id, RoleId = superAdminRole.Id });
            db.Users.Add(admin);
            await db.SaveChangesAsync();
            logger.LogWarning("Bootstrapped initial 'admin' Super Administrator account. Change password and enable MFA immediately.");
        }
    }
}
