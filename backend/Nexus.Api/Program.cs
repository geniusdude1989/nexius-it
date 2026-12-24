using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Nexus.Application.Security;
using Nexus.Infrastructure;
using Nexus.Infrastructure.Security;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.ConfigureHttpsDefaults(https =>
    {
        https.ClientCertificateMode = Microsoft.AspNetCore.Server.Kestrel.Https.ClientCertificateMode.AllowCertificate;
    });
});

builder.Host.UseSerilog((context, services, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .WriteTo.Console()
        .WriteTo.File("logs/nexus-api-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 30);
});

builder.Services.AddDataProtection();
builder.Services.AddNexusInfrastructure(builder.Configuration);
builder.Services.AddHostedService<Nexus.Infrastructure.Monitoring.OfflineDetectionService>();
builder.Services.AddHostedService<Nexus.Infrastructure.Network.NetworkMonitoringService>();
builder.Services.AddHostedService<Nexus.Infrastructure.Network.NetFlowCollectorService>();
builder.Services.AddHostedService<Nexus.Infrastructure.Database.DatabaseAutoBackupService>();

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(15)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(NexusPolicies.ManageUsers, p =>
        p.RequireRole(NexusRoles.SuperAdministrator, NexusRoles.SecurityAdministrator));
    options.AddPolicy(NexusPolicies.ManageOrganization, p =>
        p.RequireRole(NexusRoles.SuperAdministrator, NexusRoles.NetworkAdministrator));
    options.AddPolicy(NexusPolicies.ManageAssets, p =>
        p.RequireRole(NexusRoles.SuperAdministrator, NexusRoles.NetworkAdministrator, NexusRoles.ItTechnician));
    options.AddPolicy(NexusPolicies.AcknowledgeAlerts, p =>
        p.RequireRole(NexusRoles.SuperAdministrator, NexusRoles.NetworkAdministrator, NexusRoles.ItTechnician, NexusRoles.SecurityAdministrator));
    options.AddPolicy(NexusPolicies.ReadOnlyAudit, p =>
        p.RequireRole(NexusRoles.SuperAdministrator, NexusRoles.SecurityAdministrator, NexusRoles.Auditor));
    options.AddPolicy(NexusPolicies.RemoteSupport, p =>
        p.RequireRole(NexusRoles.SuperAdministrator, NexusRoles.ItTechnician));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 10;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });
builder.Services.AddSignalR(options =>
{
    options.MaximumReceiveMessageSize = 5 * 1024 * 1024;
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddCors(options =>
{
    options.AddPolicy("DashboardCors", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var app = builder.Build();

await Nexus.Infrastructure.Persistence.BootstrapSeeder.EnsureSeededAsync(app.Services, app.Logger);

app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("DashboardCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/v1/health", () => Results.Ok(new { status = "healthy", service = "Nexus.Api", utc = DateTimeOffset.UtcNow }));
app.MapHub<Nexus.Api.Hubs.NexusTelemetryHub>("/hubs/telemetry");
app.MapHub<Nexus.Api.Hubs.NexusRemoteHub>("/hubs/remote");
app.MapControllers();

app.Run();

public partial class Program { }
