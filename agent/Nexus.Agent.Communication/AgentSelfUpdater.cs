using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.Versioning;
using System.Security.Cryptography;

namespace Nexus.Agent.Communication;

[SupportedOSPlatform("windows")]
public static class AgentSelfUpdater
{
    public static async Task ApplyVerifiedUpdateAsync(string downloadUrl, string expectedSha256, CancellationToken ct = default)
    {
        var tempZip = Path.Combine(Path.GetTempPath(), $"nexus-update-{Guid.NewGuid():N}.zip");
        var stagingDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "NexusAgent",
            "staging");

        if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, recursive: true);
        Directory.CreateDirectory(stagingDir);

        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) })
        {
            var bytes = await http.GetByteArrayAsync(downloadUrl, ct);
            await File.WriteAllBytesAsync(tempZip, bytes, ct);

            var actualSha = Convert.ToHexString(SHA256.HashData(bytes));
            if (!string.Equals(actualSha, expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(tempZip);
                throw new InvalidOperationException($"Update SHA-256 mismatch! Expected {expectedSha256}, got {actualSha}.");
            }
        }

        ZipFile.ExtractToDirectory(tempZip, stagingDir, overwriteFiles: true);
        File.Delete(tempZip);

        var targetDir = AppContext.BaseDirectory.TrimEnd('\\');
        var scriptPath = Path.Combine(Path.GetTempPath(), "nexus-apply-update.cmd");
        var script = $"""
            @echo off
            timeout /t 2 /nobreak > nul
            sc stop NexusMonitoringAgent > nul 2>&1
            taskkill /F /IM Nexus.Agent.Desktop.exe > nul 2>&1
            timeout /t 2 /nobreak > nul
            xcopy "{stagingDir}\*" "{targetDir}\" /E /Y /Q > nul
            sc start NexusMonitoringAgent > nul 2>&1
            del "%~f0"
            """;
        await File.WriteAllTextAsync(scriptPath, script, ct);

        Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{scriptPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }
}
