using Nexus.Agent.Communication;
using Nexus.Agent.Security;
using Nexus.Agent.Service;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "NexusMonitoringAgent";
});

builder.Services.AddSingleton<AgentIdentityStore>();
builder.Services.AddSingleton<OfflineTelemetryBuffer>();
builder.Services.AddSingleton<NexusApiClient>();
builder.Services.AddSingleton<RemoteSupportRelayClient>();
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
