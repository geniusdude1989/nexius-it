using System.Runtime.Versioning;
using Nexus.Agent.Communication;

namespace Nexus.Agent.Tests;

public class RemoteExecutorTests
{
    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task RemoteSupportExecutor_RunsPowerShellAndListsProcessesAndServices()
    {
        var exec = new RemoteSupportExecutor();

        var (stdout, stderr, exitCode) = await exec.ExecutePowerShellAsync("Write-Output 'NEXUS_OK'");
        Assert.Equal(0, exitCode);
        Assert.Contains("NEXUS_OK", stdout);
        Assert.True(string.IsNullOrWhiteSpace(stderr));

        var procs = exec.ListProcesses();
        Assert.NotEmpty(procs);

        var svcs = exec.ListServices();
        Assert.NotEmpty(svcs);
    }
}
