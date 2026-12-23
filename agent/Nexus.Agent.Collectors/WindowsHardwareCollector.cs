using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace Nexus.Agent.Collectors;

[SupportedOSPlatform("windows")]
public sealed class WindowsHardwareCollector
{
    public HardwareSnapshot Collect()
    {
        var hostname = Environment.MachineName;
        var (manufacturer, model, totalRam) = QueryComputerSystem();
        var (smbiosUuid, serialNumber) = QuerySystemProductAndBios();
        var (cpuModel, cores, logical) = QueryProcessor();
        var (motherboard, mbSerial) = QueryBaseBoard();
        var biosVersion = QueryBiosVersion();
        var gpuModel = QueryGpu();

        var primaryMac = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                        n.OperationalStatus == OperationalStatus.Up)
            .Select(n => FormatMac(n.GetPhysicalAddress()))
            .FirstOrDefault(m => !string.IsNullOrEmpty(m)) ?? string.Empty;

        var fingerprintInput = $"{smbiosUuid}|{mbSerial}|{serialNumber}|{primaryMac}";
        var fingerprintHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintInput)));

        return new HardwareSnapshot(
            fingerprintHash,
            hostname,
            manufacturer,
            model,
            serialNumber,
            smbiosUuid,
            cpuModel,
            cores,
            logical,
            totalRam,
            motherboard,
            biosVersion,
            gpuModel);
    }

    private static (string? Manufacturer, string? Model, long TotalRam) QueryComputerSystem()
    {
        using var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Model, TotalPhysicalMemory FROM Win32_ComputerSystem");
        foreach (var obj in searcher.Get())
        {
            return (
                obj["Manufacturer"]?.ToString()?.Trim(),
                obj["Model"]?.ToString()?.Trim(),
                Convert.ToInt64(obj["TotalPhysicalMemory"] ?? 0L));
        }
        return (null, null, 0L);
    }

    private static (string? SmbiosUuid, string? SerialNumber) QuerySystemProductAndBios()
    {
        string? uuid = null;
        string? serial = null;

        using (var s1 = new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct"))
        {
            foreach (var obj in s1.Get())
            {
                uuid = obj["UUID"]?.ToString()?.Trim();
                break;
            }
        }

        using (var s2 = new ManagementObjectSearcher("SELECT SerialNumber FROM Win32_BIOS"))
        {
            foreach (var obj in s2.Get())
            {
                serial = obj["SerialNumber"]?.ToString()?.Trim();
                break;
            }
        }

        return (uuid, serial);
    }

    private static (string? CpuModel, int Cores, int Logical) QueryProcessor()
    {
        using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
        string? name = null;
        var cores = 0;
        var logical = 0;

        foreach (var obj in searcher.Get())
        {
            name ??= obj["Name"]?.ToString()?.Trim();
            cores += Convert.ToInt32(obj["NumberOfCores"] ?? 0);
            logical += Convert.ToInt32(obj["NumberOfLogicalProcessors"] ?? 0);
        }

        return (name, cores, logical == 0 ? Environment.ProcessorCount : logical);
    }

    private static (string? Motherboard, string? Serial) QueryBaseBoard()
    {
        using var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Product, SerialNumber FROM Win32_BaseBoard");
        foreach (var obj in searcher.Get())
        {
            var mfg = obj["Manufacturer"]?.ToString()?.Trim();
            var prod = obj["Product"]?.ToString()?.Trim();
            var ser = obj["SerialNumber"]?.ToString()?.Trim();
            return ($"{mfg} {prod}".Trim(), ser);
        }
        return (null, null);
    }

    private static string? QueryBiosVersion()
    {
        using var searcher = new ManagementObjectSearcher("SELECT SMBIOSBIOSVersion FROM Win32_BIOS");
        foreach (var obj in searcher.Get())
        {
            return obj["SMBIOSBIOSVersion"]?.ToString()?.Trim();
        }
        return null;
    }

    private static string? QueryGpu()
    {
        using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
        foreach (var obj in searcher.Get())
        {
            return obj["Name"]?.ToString()?.Trim();
        }
        return null;
    }

    private static string FormatMac(PhysicalAddress addr)
    {
        var bytes = addr.GetAddressBytes();
        return bytes.Length == 0 ? string.Empty : string.Join(":", bytes.Select(b => b.ToString("X2")));
    }
}
