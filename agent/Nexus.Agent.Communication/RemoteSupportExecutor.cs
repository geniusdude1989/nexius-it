using System.Diagnostics;
using System.Runtime.Versioning;
using System.ServiceProcess;

namespace Nexus.Agent.Communication;

public sealed record RemoteProcessInfo(int Pid, string Name, long WorkingSetBytes);
public sealed record RemoteServiceInfo(string ServiceName, string DisplayName, string Status);

[SupportedOSPlatform("windows")]
public sealed class RemoteSupportExecutor
{
    public async Task<(string Stdout, string Stderr, int ExitCode)> ExecutePowerShellAsync(
        string command,
        CancellationToken ct = default)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{command.Replace("\"", "\\\"")}\"",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start PowerShell.");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
        var stderrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);

        await proc.WaitForExitAsync(timeoutCts.Token);
        return (await stdoutTask, await stderrTask, proc.ExitCode);
    }

    public IReadOnlyList<RemoteProcessInfo> ListProcesses()
    {
        return Process.GetProcesses()
            .OrderByDescending(p =>
            {
                try { return p.WorkingSet64; } catch { return 0L; }
            })
            .Take(100)
            .Select(p =>
            {
                long ws = 0;
                try { ws = p.WorkingSet64; } catch { }
                return new RemoteProcessInfo(p.Id, p.ProcessName, ws);
            })
            .ToList();
    }

    public void StopProcess(int pid)
    {
        using var proc = Process.GetProcessById(pid);
        proc.Kill(entireProcessTree: true);
    }

    public IReadOnlyList<RemoteServiceInfo> ListServices()
    {
        return ServiceController.GetServices()
            .OrderBy(s => s.DisplayName)
            .Select(s => new RemoteServiceInfo(s.ServiceName, s.DisplayName, s.Status.ToString()))
            .ToList();
    }

    public void ControlService(string serviceName, string action)
    {
        using var svc = new ServiceController(serviceName);
        switch (action.ToLowerInvariant())
        {
            case "start":
                if (svc.Status != ServiceControllerStatus.Running)
                {
                    svc.Start();
                    svc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                }
                break;
            case "stop":
                if (svc.Status != ServiceControllerStatus.Stopped && svc.CanStop)
                {
                    svc.Stop();
                    svc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                }
                break;
            case "restart":
                if (svc.Status != ServiceControllerStatus.Stopped && svc.CanStop)
                {
                    svc.Stop();
                    svc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                }
                svc.Start();
                svc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                break;
            default:
                throw new ArgumentException($"Unsupported service action: {action}");
        }
    }
}
