using System.Net;
using System.Runtime.InteropServices;

namespace Nexus.Infrastructure.Network;

public static class WindowsArpAndOuiResolver
{
    [DllImport("iphlpapi.dll", ExactSpelling = true)]
    private static extern int SendARP(int destIp, int srcIp, byte[] macAddr, ref int physicalAddrLen);

    private static readonly Dictionary<string, string> OuiPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["00:0C:29"] = "VMware",
        ["00:50:56"] = "VMware",
        ["00:15:5D"] = "Microsoft Hyper-V",
        ["00:1B:21"] = "Intel",
        ["3C:FD:FE"] = "Intel",
        ["D8:CB:8A"] = "Micro-Star (MSI)",
        ["B4:2E:99"] = "GIGABYTE",
        ["00:09:0F"] = "Fortinet",
        ["F4:90:EA"] = "Ubiquiti",
        ["78:8A:20"] = "Ubiquiti",
        ["E0:63:DA"] = "Ubiquiti",
        ["D4:CA:6D"] = "MikroTik",
        ["4C:5E:0C"] = "MikroTik",
        ["00:1A:A0"] = "Dell",
        ["F8:BC:12"] = "Dell",
        ["3C:D9:2B"] = "Hewlett Packard",
        ["94:57:A5"] = "Hewlett Packard",
        ["00:1E:67"] = "Intel",
        ["B0:BE:76"] = "TP-Link",
        ["50:C7:BF"] = "TP-Link",
        ["00:11:32"] = "Synology",
        ["00:80:77"] = "Brother",
        ["00:1E:8F"] = "Canon",
        ["C0:56:E3"] = "Hikvision"
    };

    public static string? ResolveMacAddress(IPAddress ip)
    {
        if (!OperatingSystem.IsWindows() || ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return null;
        }

        try
        {
            var destIp = BitConverter.ToInt32(ip.GetAddressBytes(), 0);
            var mac = new byte[6];
            var len = mac.Length;
            var res = SendARP(destIp, 0, mac, ref len);
            if (res == 0 && len == 6)
            {
                return string.Join(":", mac.Select(b => b.ToString("X2")));
            }
        }
        catch
        {
            // Host is outside local L2 broadcast domain
        }

        return null;
    }

    public static string? LookupVendor(string? macAddress)
    {
        if (string.IsNullOrWhiteSpace(macAddress) || macAddress.Length < 8) return null;
        var prefix = macAddress[..8].Replace('-', ':').ToUpperInvariant();
        return OuiPrefixes.TryGetValue(prefix, out var vendor) ? vendor : null;
    }
}
