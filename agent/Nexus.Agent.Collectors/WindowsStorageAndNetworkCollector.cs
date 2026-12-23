using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace Nexus.Agent.Collectors;

[SupportedOSPlatform("windows")]
public sealed class WindowsStorageAndNetworkCollector
{
    public OsSnapshot CollectOs()
    {
        string name = RuntimeInformation.OSDescription;
        string? build = Environment.OSVersion.Version.Build.ToString();
        DateTimeOffset? lastBoot = null;

        using var searcher = new ManagementObjectSearcher("SELECT Caption, Version, BuildNumber, OSArchitecture, LastBootUpTime FROM Win32_OperatingSystem");
        foreach (var obj in searcher.Get())
        {
            name = obj["Caption"]?.ToString()?.Trim() ?? name;
            build = obj["BuildNumber"]?.ToString()?.Trim() ?? build;
            var rawBoot = obj["LastBootUpTime"]?.ToString();
            if (!string.IsNullOrEmpty(rawBoot))
            {
                lastBoot = ManagementDateTimeConverter.ToDateTime(rawBoot).ToUniversalTime();
            }
            return new OsSnapshot(
                name,
                null,
                obj["Version"]?.ToString()?.Trim(),
                build,
                obj["OSArchitecture"]?.ToString()?.Trim(),
                Environment.TickCount64 / 1000,
                lastBoot);
        }

        return new OsSnapshot(name, null, Environment.OSVersion.Version.ToString(), build, RuntimeInformation.OSArchitecture.ToString(), Environment.TickCount64 / 1000, lastBoot);
    }

    public IReadOnlyList<DiskSnapshot> CollectDisks()
    {
        var smartPredictFailure = QuerySmartPredictFailure();
        var disks = new List<DiskSnapshot>();

        using var searcher = new ManagementObjectSearcher("SELECT DeviceID, Model, SerialNumber, InterfaceType, Size, Status FROM Win32_DiskDrive");
        foreach (var obj in searcher.Get())
        {
            var model = obj["Model"]?.ToString()?.Trim() ?? "Unknown Disk";
            var serial = obj["SerialNumber"]?.ToString()?.Trim();
            var iface = obj["InterfaceType"]?.ToString()?.Trim();
            var size = Convert.ToInt64(obj["Size"] ?? 0L);
            var wmiStatus = obj["Status"]?.ToString()?.Trim() ?? "OK";

            var smartStatus = smartPredictFailure.Any(x => x) ? "Warning (SMART PredictFailure)" : wmiStatus;
            disks.Add(new DiskSnapshot(model, serial, iface, size, smartStatus));
        }

        return disks;
    }

    private static IReadOnlyList<bool> QuerySmartPredictFailure()
    {
        var list = new List<bool>();
        try
        {
            using var searcher = new ManagementObjectSearcher(@"root\WMI", "SELECT PredictFailure FROM MSStorageDriver_FailurePredictStatus");
            foreach (var obj in searcher.Get())
            {
                list.Add(Convert.ToBoolean(obj["PredictFailure"] ?? false));
            }
        }
        catch
        {
            // Not supported on some virtual/NVMe controllers or non-elevated sessions
        }
        return list;
    }

    public IReadOnlyList<VolumeSnapshot> CollectVolumes()
    {
        var volumes = new List<VolumeSnapshot>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
            var total = drive.TotalSize;
            var free = drive.AvailableFreeSpace;
            var used = Math.Max(0, total - free);
            var freePct = total > 0 ? Math.Round((double)free / total * 100.0, 2) : 0.0;

            volumes.Add(new VolumeSnapshot(
                drive.Name.TrimEnd('\\'),
                string.IsNullOrWhiteSpace(drive.VolumeLabel) ? null : drive.VolumeLabel,
                drive.DriveFormat,
                total,
                used,
                free,
                freePct));
        }
        return volumes;
    }

    public IReadOnlyList<NetworkInterfaceSnapshot> CollectNetworkInterfaces()
    {
        var list = new List<NetworkInterfaceSnapshot>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            var props = nic.GetIPProperties();
            var ipv4 = props.UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
            var ipv6 = props.UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetworkV6)?.Address.ToString();
            var gateway = props.GatewayAddresses
                .FirstOrDefault(g => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
            var dns = string.Join(", ", props.DnsAddresses.Select(d => d.ToString()));

            var stats = nic.GetIPStatistics();
            var macBytes = nic.GetPhysicalAddress().GetAddressBytes();
            var mac = macBytes.Length == 0 ? null : string.Join(":", macBytes.Select(b => b.ToString("X2")));

            list.Add(new NetworkInterfaceSnapshot(
                nic.Name,
                nic.Description,
                mac,
                ipv4,
                ipv6,
                gateway,
                string.IsNullOrWhiteSpace(dns) ? null : dns,
                nic.Speed,
                nic.OperationalStatus.ToString(),
                stats.BytesReceived,
                stats.BytesSent,
                stats.IncomingPacketsWithErrors + stats.OutgoingPacketsWithErrors));
        }
        return list;
    }

    public IReadOnlyList<SoftwareSnapshot> CollectInstalledSoftware()
    {
        var apps = new Dictionary<string, SoftwareSnapshot>(StringComparer.OrdinalIgnoreCase);
        var registryPaths = new[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall")
        };

        foreach (var (hive, view, subKeyPath) in registryPaths)
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var uninstallKey = baseKey.OpenSubKey(subKeyPath);
            if (uninstallKey is null) continue;

            foreach (var subName in uninstallKey.GetSubKeyNames())
            {
                using var appKey = uninstallKey.OpenSubKey(subName);
                var displayName = appKey?.GetValue("DisplayName")?.ToString()?.Trim();
                if (string.IsNullOrWhiteSpace(displayName)) continue;

                var version = appKey?.GetValue("DisplayVersion")?.ToString()?.Trim();
                var publisher = appKey?.GetValue("Publisher")?.ToString()?.Trim();
                var installDate = appKey?.GetValue("InstallDate")?.ToString()?.Trim();

                var key = $"{displayName}|{version}";
                apps.TryAdd(key, new SoftwareSnapshot(displayName, version, publisher, installDate));
            }
        }

        return apps.Values.OrderBy(a => a.Name).ToList();
    }
}
