using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;

namespace Nexus.Agent.Collectors;

[SupportedOSPlatform("windows")]
public sealed class WindowsPerformanceCollector : IDisposable
{
    private readonly PerformanceCounter _cpuCounter;
    private readonly PerformanceCounter _ramAvailMbCounter;
    private readonly PerformanceCounter _diskReadBpsCounter;
    private readonly PerformanceCounter _diskWriteBpsCounter;
    private readonly PerformanceCounter _diskQueueCounter;
    private readonly WindowsStorageAndNetworkCollector _storageCollector;
    private readonly long _totalRamBytes;

    private long _prevRxBytes;
    private long _prevTxBytes;
    private DateTimeOffset _prevNetSampleAt;

    public WindowsPerformanceCollector(WindowsStorageAndNetworkCollector storageCollector)
    {
        _storageCollector = storageCollector;
        _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total", true);
        _ramAvailMbCounter = new PerformanceCounter("Memory", "Available MBytes", true);
        _diskReadBpsCounter = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total", true);
        _diskWriteBpsCounter = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total", true);
        _diskQueueCounter = new PerformanceCounter("PhysicalDisk", "Current Disk Queue Length", "_Total", true);

        _totalRamBytes = QueryTotalRamBytes();

        // Prime first delta counters
        _cpuCounter.NextValue();
        _diskReadBpsCounter.NextValue();
        _diskWriteBpsCounter.NextValue();
        (_prevRxBytes, _prevTxBytes) = ReadTotalNetworkBytes();
        _prevNetSampleAt = DateTimeOffset.UtcNow;
    }

    public PerformanceMetricSample Sample()
    {
        var cpu = Math.Round(Math.Clamp(_cpuCounter.NextValue(), 0, 100), 2);
        var availBytes = (long)_ramAvailMbCounter.NextValue() * 1024L * 1024L;
        var usedBytes = Math.Max(0, _totalRamBytes - availBytes);
        var ramPct = _totalRamBytes > 0 ? Math.Round((double)usedBytes / _totalRamBytes * 100.0, 2) : 0.0;

        var diskRead = Math.Round(_diskReadBpsCounter.NextValue(), 2);
        var diskWrite = Math.Round(_diskWriteBpsCounter.NextValue(), 2);
        var diskQueue = Math.Round(_diskQueueCounter.NextValue(), 2);

        var now = DateTimeOffset.UtcNow;
        var (rx, tx) = ReadTotalNetworkBytes();
        var elapsedSec = Math.Max(0.1, (now - _prevNetSampleAt).TotalSeconds);
        var rxRate = (long)Math.Max(0, (rx - _prevRxBytes) / elapsedSec);
        var txRate = (long)Math.Max(0, (tx - _prevTxBytes) / elapsedSec);
        _prevRxBytes = rx;
        _prevTxBytes = tx;
        _prevNetSampleAt = now;

        return new PerformanceMetricSample(
            Guid.NewGuid(),
            cpu,
            usedBytes,
            availBytes,
            ramPct,
            diskRead,
            diskWrite,
            diskQueue,
            rxRate,
            txRate,
            _storageCollector.CollectVolumes(),
            now);
    }

    private static long QueryTotalRamBytes()
    {
        using var searcher = new ManagementObjectSearcher("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
        foreach (var obj in searcher.Get())
        {
            return Convert.ToInt64(obj["TotalPhysicalMemory"] ?? 0L);
        }
        return 0L;
    }

    private static (long Rx, long Tx) ReadTotalNetworkBytes()
    {
        long rx = 0, tx = 0;
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                nic.OperationalStatus != OperationalStatus.Up) continue;
            var stats = nic.GetIPStatistics();
            rx += stats.BytesReceived;
            tx += stats.BytesSent;
        }
        return (rx, tx);
    }

    public void Dispose()
    {
        _cpuCounter.Dispose();
        _ramAvailMbCounter.Dispose();
        _diskReadBpsCounter.Dispose();
        _diskWriteBpsCounter.Dispose();
        _diskQueueCounter.Dispose();
    }
}
