using System.Buffers.Binary;
using Nexus.Infrastructure.Network;

namespace Nexus.Tests;

public class BandwidthTests
{
    [Fact]
    public void ParseNetFlowV5_DecodesRealBinaryFlowRecord()
    {
        // 24-byte NetFlow v5 header + 1x 48-byte flow record
        var packet = new byte[24 + 48];
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(0, 2), 5); // version = 5
        BinaryPrimitives.WriteUInt16BigEndian(packet.AsSpan(2, 2), 1); // count = 1

        // Flow record at offset 24: src=192.168.10.25, dst=8.8.8.8, octets=1048576
        packet[24] = 192; packet[25] = 168; packet[26] = 10; packet[27] = 25;
        packet[28] = 8;   packet[29] = 8;   packet[30] = 8;  packet[31] = 8;
        BinaryPrimitives.WriteUInt32BigEndian(packet.AsSpan(24 + 20, 4), 1048576);

        var flows = NetFlowCollectorService.ParseNetFlowV5(packet);

        Assert.Single(flows);
        Assert.Equal("192.168.10.25", flows[0].SrcIp);
        Assert.Equal("8.8.8.8", flows[0].DstIp);
        Assert.Equal(1048576L, flows[0].Octets);
    }
}
