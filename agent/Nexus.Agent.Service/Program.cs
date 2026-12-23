using System.Runtime.Versioning;
using Nexus.Agent.Collectors;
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

if (args.Contains("--enroll", StringComparer.OrdinalIgnoreCase) && OperatingSystem.IsWindows())
{
    await RunEnrollmentAsync(host.Services, args);
    return;
}

host.Run();

[SupportedOSPlatform("windows")]
static async Task RunEnrollmentAsync(IServiceProvider services, string[] args)
{
    string? serverUrl = GetArgValue(args, "--server");
    string? token = GetArgValue(args, "--token");

    if (string.IsNullOrWhiteSpace(serverUrl) || string.IsNullOrWhiteSpace(token))
    {
        Console.Error.WriteLine("Usage: Nexus.Agent.Service.exe --enroll --server <https://server:port> --token <TOKEN>");
        Environment.ExitCode = 1;
        return;
    }

    var hw = new WindowsHardwareCollector().Collect();
    var nics = new WindowsStorageAndNetworkCollector().CollectNetworkInterfaces();
    var primaryIp = nics.FirstOrDefault(n => n.OperationalStatus == "Up" && !string.IsNullOrEmpty(n.IPv4Address))?.IPv4Address;
    var primaryMac = nics.FirstOrDefault(n => n.OperationalStatus == "Up" && !string.IsNullOrEmpty(n.MacAddress))?.MacAddress;

    var client = services.GetRequiredService<NexusApiClient>();
    var ok = await client.EnrollAsync(serverUrl, token, hw.HardwareFingerprintHash, hw.Hostname, primaryIp, primaryMac, "1.0.0");
    if (!ok)
    {
        Console.Error.WriteLine("Enrollment failed. Check server URL, token validity, and TLS trust.");
        Environment.ExitCode = 1;
        return;
    }

    Console.WriteLine($"Successfully enrolled {hw.Hostname} with NEXUS server {serverUrl}.");
}

static string? GetArgValue(string[] args, string flag)
{
    for (var i = 0; i < args.Length - 1; i++)
    {
        if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
        {
            return args[i + 1];
        }
    }
    return null;
}
