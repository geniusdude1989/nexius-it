using System.Runtime.Versioning;
using Nexus.Agent.Collectors;

namespace Nexus.Agent.Tests;

public class CollectorIntegrationTests
{
    [Fact]
    [SupportedOSPlatform("windows")]
    public void HardwareAndStorageCollectors_CollectRealHostTelemetry()
    {
        var hwCollector = new WindowsHardwareCollector();
        var hw = hwCollector.Collect();

        Assert.False(string.IsNullOrWhiteSpace(hw.Hostname));
        Assert.False(string.IsNullOrWhiteSpace(hw.HardwareFingerprintHash));
        Assert.False(string.IsNullOrWhiteSpace(hw.CpuModel));
        Assert.True(hw.LogicalProcessors > 0);
        Assert.True(hw.TotalRamBytes > 0);

        var storageNet = new WindowsStorageAndNetworkCollector();
        var os = storageNet.CollectOs();
        var disks = storageNet.CollectDisks();
        var volumes = storageNet.CollectVolumes();
        var nics = storageNet.CollectNetworkInterfaces();
        var software = storageNet.CollectInstalledSoftware();

        Assert.False(string.IsNullOrWhiteSpace(os.Name));
        Assert.NotEmpty(disks);
        Assert.NotEmpty(volumes);
        Assert.NotEmpty(nics);
        Assert.NotEmpty(software);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task PerformanceCollector_SamplesRealCpuAndRam()
    {
        var storageNet = new WindowsStorageAndNetworkCollector();
        using var perf = new WindowsPerformanceCollector(storageNet);

        await Task.Delay(500);
        var sample = perf.Sample();

        Assert.InRange(sample.CpuUsagePercent, 0, 100);
        Assert.True(sample.RamUsedBytes > 0);
        Assert.True(sample.RamAvailableBytes > 0);
        Assert.InRange(sample.RamUsagePercent, 0.1, 100);
        Assert.NotEmpty(sample.Volumes);
    }
}
