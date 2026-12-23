using System.Net;

namespace Nexus.Infrastructure.Network;

public static class CidrRangeHelper
{
    public static IReadOnlyList<IPAddress> ExpandIpv4Cidr(string cidr, int maxHosts = 4096)
    {
        var parts = cidr.Trim().Split('/');
        if (parts.Length != 2 || !IPAddress.TryParse(parts[0], out var baseIp) ||
            baseIp.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
            !int.TryParse(parts[1], out var prefix) || prefix < 20 || prefix > 32)
        {
            throw new ArgumentException("Invalid IPv4 CIDR. Prefix must be between /20 and /32.");
        }

        var ipBytes = baseIp.GetAddressBytes();
        uint ipUint = ((uint)ipBytes[0] << 24) | ((uint)ipBytes[1] << 16) | ((uint)ipBytes[2] << 8) | ipBytes[3];
        uint mask = prefix == 0 ? 0 : 0xFFFFFFFF << (32 - prefix);
        uint network = ipUint & mask;
        uint broadcast = network | ~mask;

        if (prefix == 32)
        {
            return [baseIp];
        }

        var results = new List<IPAddress>();
        for (uint addr = network + 1; addr < broadcast && results.Count < maxHosts; addr++)
        {
            var bytes = new byte[]
            {
                (byte)((addr >> 24) & 0xFF),
                (byte)((addr >> 16) & 0xFF),
                (byte)((addr >> 8) & 0xFF),
                (byte)(addr & 0xFF)
            };
            results.Add(new IPAddress(bytes));
        }
        return results;
    }
}
