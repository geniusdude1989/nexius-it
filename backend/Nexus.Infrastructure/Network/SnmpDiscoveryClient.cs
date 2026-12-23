using System.Net;
using Lextm.SharpSnmpLib;
using Lextm.SharpSnmpLib.Messaging;
using Lextm.SharpSnmpLib.Security;

namespace Nexus.Infrastructure.Network;

public sealed record SnmpDeviceProfile(
    bool Available,
    string Version,
    string? SysDescr,
    string? SysObjectId,
    string? SysName,
    IReadOnlyList<SnmpInterfaceInfo> Interfaces,
    IReadOnlyList<string> LldpNeighborNames,
    IReadOnlyList<string> BridgeMacAddresses);

public sealed record SnmpInterfaceInfo(
    int IfIndex,
    string Name,
    string? MacAddress,
    long SpeedBps,
    string AdminStatus,
    string OperStatus,
    long InOctets,
    long OutOctets,
    long InErrors,
    long OutErrors);

public sealed class SnmpDiscoveryClient
{
    private const int TimeoutMs = 1500;

    public async Task<SnmpDeviceProfile?> ProbeAsync(
        IPAddress ip,
        string? community = "public",
        string? v3User = null,
        string? v3AuthPass = null,
        CancellationToken ct = default)
    {
        var endpoint = new IPEndPoint(ip, 161);

        if (!string.IsNullOrWhiteSpace(v3User))
        {
            var v3 = await TryProbeV3Async(endpoint, v3User, v3AuthPass, ct);
            if (v3 is not null) return v3;
        }

        if (!string.IsNullOrWhiteSpace(community))
        {
            return await TryProbeV2cAsync(endpoint, community, ct);
        }

        return null;
    }

    private static async Task<SnmpDeviceProfile?> TryProbeV2cAsync(IPEndPoint endpoint, string community, CancellationToken ct)
    {
        try
        {
            var comm = new OctetString(community);
            var vars = new List<Variable>
            {
                new(new ObjectIdentifier("1.3.6.1.2.1.1.1.0")), // sysDescr
                new(new ObjectIdentifier("1.3.6.1.2.1.1.2.0")), // sysObjectID
                new(new ObjectIdentifier("1.3.6.1.2.1.1.5.0"))  // sysName
            };

            var response = await Task.Run(() =>
                Messenger.Get(VersionCode.V2, endpoint, comm, vars, TimeoutMs), ct);

            if (response.Count == 0) return null;

            var sysDescr = response.ElementAtOrDefault(0)?.Data.ToString();
            var sysObjId = response.ElementAtOrDefault(1)?.Data.ToString();
            var sysName = response.ElementAtOrDefault(2)?.Data.ToString();

            var interfaces = await WalkInterfacesV2cAsync(endpoint, comm, ct);
            var lldpNeighbors = await WalkStringsV2cAsync(endpoint, comm, "1.0.8802.1.1.2.1.4.1.1.9", ct);
            var bridgeMacs = await WalkBridgeMacsV2cAsync(endpoint, comm, ct);

            return new SnmpDeviceProfile(true, "v2c", sysDescr, sysObjId, sysName, interfaces, lldpNeighbors, bridgeMacs);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<SnmpDeviceProfile?> TryProbeV3Async(IPEndPoint endpoint, string user, string? authPass, CancellationToken ct)
    {
        try
        {
            var discovery = Messenger.GetNextDiscovery(SnmpType.GetRequestPdu);
            var report = await Task.Run(() => discovery.GetResponse(TimeoutMs, endpoint), ct);

            IAuthenticationProvider auth = string.IsNullOrEmpty(authPass)
                ? DefaultAuthenticationProvider.Instance
                : new SHA1AuthenticationProvider(new OctetString(authPass));
            var priv = DefaultPrivacyProvider.DefaultPair;

            var request = new GetRequestMessage(
                VersionCode.V3,
                Messenger.NextMessageId,
                Messenger.NextRequestId,
                new OctetString(user),
                OctetString.Empty,
                new List<Variable>
                {
                    new(new ObjectIdentifier("1.3.6.1.2.1.1.1.0")),
                    new(new ObjectIdentifier("1.3.6.1.2.1.1.2.0")),
                    new(new ObjectIdentifier("1.3.6.1.2.1.1.5.0"))
                },
                priv,
                Messenger.MaxMessageSize,
                report);

            var reply = await Task.Run(() => request.GetResponse(TimeoutMs, endpoint), ct);
            var pdu = reply.Pdu();
            if (pdu.ErrorStatus.ToInt32() != 0 || pdu.Variables.Count == 0) return null;

            return new SnmpDeviceProfile(
                true,
                "v3",
                pdu.Variables.ElementAtOrDefault(0)?.Data.ToString(),
                pdu.Variables.ElementAtOrDefault(1)?.Data.ToString(),
                pdu.Variables.ElementAtOrDefault(2)?.Data.ToString(),
                Array.Empty<SnmpInterfaceInfo>(),
                Array.Empty<string>(),
                Array.Empty<string>());
        }
        catch
        {
            return null;
        }
    }

    private static async Task<IReadOnlyList<SnmpInterfaceInfo>> WalkInterfacesV2cAsync(
        IPEndPoint endpoint,
        OctetString community,
        CancellationToken ct)
    {
        try
        {
            var table = new Dictionary<int, SnmpInterfaceInfo>();
            var names = await WalkTableV2cAsync(endpoint, community, "1.3.6.1.2.1.2.2.1.2", ct);
            var speeds = await WalkTableV2cAsync(endpoint, community, "1.3.6.1.2.1.2.2.1.5", ct);
            var adminSt = await WalkTableV2cAsync(endpoint, community, "1.3.6.1.2.1.2.2.1.7", ct);
            var operSt = await WalkTableV2cAsync(endpoint, community, "1.3.6.1.2.1.2.2.1.8", ct);
            var inOct = await WalkTableV2cAsync(endpoint, community, "1.3.6.1.2.1.2.2.1.10", ct);
            var outOct = await WalkTableV2cAsync(endpoint, community, "1.3.6.1.2.1.2.2.1.16", ct);

            foreach (var (idx, nameData) in names)
            {
                var speed = speeds.TryGetValue(idx, out var sp) && long.TryParse(sp.ToString(), out var sVal) ? sVal : 0L;
                var adm = adminSt.TryGetValue(idx, out var a) && a.ToString() == "1" ? "Up" : "Down";
                var opr = operSt.TryGetValue(idx, out var o) && o.ToString() == "1" ? "Up" : "Down";
                var rx = inOct.TryGetValue(idx, out var r) && long.TryParse(r.ToString(), out var rVal) ? rVal : 0L;
                var tx = outOct.TryGetValue(idx, out var t) && long.TryParse(t.ToString(), out var tVal) ? tVal : 0L;

                table[idx] = new SnmpInterfaceInfo(idx, nameData.ToString(), null, speed, adm, opr, rx, tx, 0, 0);
            }
            return table.Values.ToList();
        }
        catch
        {
            return Array.Empty<SnmpInterfaceInfo>();
        }
    }

    private static async Task<Dictionary<int, ISnmpData>> WalkTableV2cAsync(
        IPEndPoint endpoint,
        OctetString community,
        string baseOid,
        CancellationToken ct)
    {
        var list = new List<Variable>();
        await Task.Run(() => Messenger.Walk(VersionCode.V2, endpoint, community, new ObjectIdentifier(baseOid), list, TimeoutMs, WalkMode.WithinSubtree), ct);
        var dict = new Dictionary<int, ISnmpData>();
        foreach (var v in list)
        {
            var oidParts = v.Id.ToString().Split('.');
            if (int.TryParse(oidParts[^1], out var idx))
            {
                dict[idx] = v.Data;
            }
        }
        return dict;
    }

    private static async Task<IReadOnlyList<string>> WalkStringsV2cAsync(
        IPEndPoint endpoint,
        OctetString community,
        string baseOid,
        CancellationToken ct)
    {
        try
        {
            var list = new List<Variable>();
            await Task.Run(() => Messenger.Walk(VersionCode.V2, endpoint, community, new ObjectIdentifier(baseOid), list, TimeoutMs, WalkMode.WithinSubtree), ct);
            return list.Select(v => v.Data.ToString()).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static async Task<IReadOnlyList<string>> WalkBridgeMacsV2cAsync(
        IPEndPoint endpoint,
        OctetString community,
        CancellationToken ct)
    {
        try
        {
            var list = new List<Variable>();
            await Task.Run(() => Messenger.Walk(VersionCode.V2, endpoint, community, new ObjectIdentifier("1.3.6.1.2.1.17.4.3.1.1"), list, TimeoutMs, WalkMode.WithinSubtree), ct);
            var macs = new List<string>();
            foreach (var v in list)
            {
                if (v.Data is OctetString oct)
                {
                    var bytes = oct.GetRaw();
                    if (bytes.Length == 6)
                    {
                        macs.Add(string.Join(":", bytes.Select(b => b.ToString("X2"))));
                    }
                }
            }
            return macs.Distinct().ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
