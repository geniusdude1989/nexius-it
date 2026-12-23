using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Nexus.Api.Hubs;
using Nexus.Api.Security;
using Nexus.Application.DTOs;
using Nexus.Domain.Entities;
using Nexus.Domain.Enums;
using Nexus.Infrastructure.Monitoring;
using Nexus.Infrastructure.Persistence;

namespace Nexus.Api.Controllers;

[ApiController]
[Route("api/v1/agent")]
[RequireDeviceCertificate]
public class AgentTelemetryController : ControllerBase
{
    private readonly NexusDbContext _db;
    private readonly AlertEvaluatorService _alerts;
    private readonly IHubContext<NexusTelemetryHub> _hub;

    public AgentTelemetryController(
        NexusDbContext db,
        AlertEvaluatorService alerts,
        IHubContext<NexusTelemetryHub> hub)
    {
        _db = db;
        _alerts = alerts;
        _hub = hub;
    }

    private Guid AuthenticatedDeviceId => (Guid)HttpContext.Items[RequireDeviceCertificateAttribute.DeviceIdItemKey]!;

    [HttpPost("heartbeat")]
    public async Task<IActionResult> Heartbeat([FromBody] HeartbeatIngestRequest request, CancellationToken ct)
    {
        var deviceId = AuthenticatedDeviceId;
        var device = await _db.Devices
            .Include(d => d.OperatingSystem)
            .FirstOrDefaultAsync(d => d.Id == deviceId, ct);

        if (device is null) return NotFound();

        var now = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.IpAddress) && device.PrimaryIpAddress != request.IpAddress)
        {
            _db.DeviceHistory.Add(new DeviceHistory
            {
                DeviceId = device.Id,
                EventType = "IP_CHANGED",
                OldValue = device.PrimaryIpAddress,
                NewValue = request.IpAddress,
                RecordedAt = now
            });
            device.PrimaryIpAddress = request.IpAddress;
        }

        device.AgentVersion = request.AgentVersion;
        device.LastHeartbeatAt = now;
        device.UpdatedAt = now;
        if (device.Status == DeviceStatus.Offline || device.Status == DeviceStatus.Pending)
        {
            device.Status = DeviceStatus.Online;
        }

        if (device.OperatingSystem is not null)
        {
            device.OperatingSystem.UptimeSeconds = request.UptimeSeconds;
            device.OperatingSystem.UpdatedAt = now;
        }

        _db.DeviceHeartbeats.Add(new DeviceHeartbeat
        {
            DeviceId = device.Id,
            IpAddress = request.IpAddress,
            AgentVersion = request.AgentVersion,
            UptimeSeconds = request.UptimeSeconds,
            ReceivedAt = now
        });

        await _alerts.ResolveIfActiveAsync(device.Id, "DEVICE_OFFLINE", ct);
        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("DeviceHeartbeat", new
        {
            deviceId = device.Id,
            status = device.Status.ToString(),
            lastHeartbeatAt = now
        }, ct);

        return Ok(new { receivedAt = now });
    }

    [HttpPost("metrics/batch")]
    public async Task<IActionResult> IngestMetrics([FromBody] PerformanceMetricIngestRequest request, CancellationToken ct)
    {
        var deviceId = AuthenticatedDeviceId;
        var duplicate = await _db.DeviceMetrics
            .AsNoTracking()
            .AnyAsync(m => m.DeviceId == deviceId && m.BatchId == request.BatchId, ct);

        if (duplicate)
        {
            return Ok(new { deduplicated = true });
        }

        var device = await _db.Devices
            .Include(d => d.Volumes)
            .FirstOrDefaultAsync(d => d.Id == deviceId, ct);

        if (device is null) return NotFound();

        var now = DateTimeOffset.UtcNow;
        device.LastHeartbeatAt = now;
        device.UpdatedAt = now;

        _db.DeviceMetrics.Add(new DeviceMetric
        {
            DeviceId = device.Id,
            BatchId = request.BatchId,
            CpuUsagePercent = request.CpuUsagePercent,
            RamUsedBytes = request.RamUsedBytes,
            RamAvailableBytes = request.RamAvailableBytes,
            RamUsagePercent = request.RamUsagePercent,
            DiskReadBytesPerSec = request.DiskReadBytesPerSec,
            DiskWriteBytesPerSec = request.DiskWriteBytesPerSec,
            DiskQueueLength = request.DiskQueueLength,
            NetworkRxBytesPerSec = request.NetworkRxBytesPerSec,
            NetworkTxBytesPerSec = request.NetworkTxBytesPerSec,
            RecordedAt = request.RecordedAtUtc
        });

        if (request.Volumes.Count > 0)
        {
            _db.DeviceVolumes.RemoveRange(device.Volumes);
            foreach (var v in request.Volumes)
            {
                _db.DeviceVolumes.Add(new DeviceVolume
                {
                    DeviceId = device.Id,
                    DriveLetter = v.DriveLetter,
                    Label = v.Label,
                    FileSystem = v.FileSystem,
                    TotalBytes = v.TotalBytes,
                    UsedBytes = v.UsedBytes,
                    FreeBytes = v.FreeBytes,
                    FreePercent = v.FreePercent,
                    UpdatedAt = now
                });
            }
        }

        var alerts = await _alerts.EvaluateMetricAsync(
            device, request.CpuUsagePercent, request.RamUsagePercent, device.Volumes, ct);

        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("MetricReceived", new
        {
            deviceId = device.Id,
            cpuUsagePercent = request.CpuUsagePercent,
            ramUsagePercent = request.RamUsagePercent,
            recordedAt = request.RecordedAtUtc,
            status = device.Status.ToString()
        }, ct);

        if (alerts.Count > 0)
        {
            await _hub.Clients.All.SendAsync("AlertTriggered", new { deviceId = device.Id, count = alerts.Count }, ct);
        }

        return Ok(new { stored = true });
    }

    [HttpPost("inventory")]
    public async Task<IActionResult> IngestInventory([FromBody] InventoryIngestRequest request, CancellationToken ct)
    {
        var deviceId = AuthenticatedDeviceId;
        var device = await _db.Devices
            .Include(d => d.Hardware)
            .Include(d => d.OperatingSystem)
            .Include(d => d.Disks)
            .Include(d => d.Volumes)
            .Include(d => d.NetworkInterfaces)
            .Include(d => d.Software)
            .FirstOrDefaultAsync(d => d.Id == deviceId, ct);

        if (device is null) return NotFound();

        var now = DateTimeOffset.UtcNow;
        if (device.Hostname != request.Hardware.Hostname)
        {
            _db.DeviceHistory.Add(new DeviceHistory
            {
                DeviceId = device.Id,
                EventType = "HOSTNAME_CHANGED",
                OldValue = device.Hostname,
                NewValue = request.Hardware.Hostname,
                RecordedAt = now
            });
            device.Hostname = request.Hardware.Hostname;
        }

        device.AgentVersion = request.AgentVersion;
        device.LastInventoryAt = now;
        device.LastHeartbeatAt = now;
        device.UpdatedAt = now;

        // Hardware upsert
        if (device.Hardware is null)
        {
            device.Hardware = new DeviceHardware { DeviceId = device.Id };
            _db.DeviceHardware.Add(device.Hardware);
        }
        device.Hardware.Manufacturer = request.Hardware.Manufacturer;
        device.Hardware.Model = request.Hardware.Model;
        device.Hardware.SerialNumber = request.Hardware.SerialNumber;
        device.Hardware.SmbiosUuid = request.Hardware.SmbiosUuid;
        device.Hardware.CpuModel = request.Hardware.CpuModel;
        device.Hardware.CpuCores = request.Hardware.CpuCores;
        device.Hardware.LogicalProcessors = request.Hardware.LogicalProcessors;
        device.Hardware.TotalRamBytes = request.Hardware.TotalRamBytes;
        device.Hardware.Motherboard = request.Hardware.Motherboard;
        device.Hardware.BiosVersion = request.Hardware.BiosVersion;
        device.Hardware.GpuModel = request.Hardware.GpuModel;
        device.Hardware.UpdatedAt = now;

        // OS upsert
        if (device.OperatingSystem is null)
        {
            device.OperatingSystem = new DeviceOperatingSystem { DeviceId = device.Id };
            _db.DeviceOperatingSystems.Add(device.OperatingSystem);
        }
        device.OperatingSystem.Name = request.OperatingSystem.Name;
        device.OperatingSystem.Edition = request.OperatingSystem.Edition;
        device.OperatingSystem.Version = request.OperatingSystem.Version;
        device.OperatingSystem.BuildNumber = request.OperatingSystem.BuildNumber;
        device.OperatingSystem.Architecture = request.OperatingSystem.Architecture;
        device.OperatingSystem.UptimeSeconds = request.OperatingSystem.UptimeSeconds;
        device.OperatingSystem.LastBootAt = request.OperatingSystem.LastBootAt;
        device.OperatingSystem.UpdatedAt = now;

        if (request.OperatingSystem.Name.Contains("Server", StringComparison.OrdinalIgnoreCase))
        {
            device.Category = DeviceCategory.Server;
        }

        // Disks replace + SMART check
        _db.DeviceDisks.RemoveRange(device.Disks);
        foreach (var d in request.Disks)
        {
            _db.DeviceDisks.Add(new DeviceDisk
            {
                DeviceId = device.Id,
                Model = d.Model,
                SerialNumber = d.SerialNumber,
                InterfaceType = d.InterfaceType,
                CapacityBytes = d.CapacityBytes,
                SmartHealthStatus = d.SmartHealthStatus,
                UpdatedAt = now
            });

            if (!string.Equals(d.SmartHealthStatus, "OK", StringComparison.OrdinalIgnoreCase))
            {
                await _alerts.UpsertAlertAsync(device.Id, "DISK_SMART_WARNING", AlertSeverity.Critical,
                    "Disk SMART Health Warning", $"Disk {d.Model} reported status: {d.SmartHealthStatus}", ct);
            }
        }

        // Volumes replace
        _db.DeviceVolumes.RemoveRange(device.Volumes);
        foreach (var v in request.Volumes)
        {
            _db.DeviceVolumes.Add(new DeviceVolume
            {
                DeviceId = device.Id,
                DriveLetter = v.DriveLetter,
                Label = v.Label,
                FileSystem = v.FileSystem,
                TotalBytes = v.TotalBytes,
                UsedBytes = v.UsedBytes,
                FreeBytes = v.FreeBytes,
                FreePercent = v.FreePercent,
                UpdatedAt = now
            });
        }

        // Network interfaces replace
        _db.DeviceNetworkInterfaces.RemoveRange(device.NetworkInterfaces);
        foreach (var nic in request.NetworkInterfaces)
        {
            _db.DeviceNetworkInterfaces.Add(new DeviceNetworkInterface
            {
                DeviceId = device.Id,
                Name = nic.Name,
                Description = nic.Description,
                MacAddress = nic.MacAddress,
                IPv4Address = nic.IPv4Address,
                IPv6Address = nic.IPv6Address,
                Gateway = nic.Gateway,
                DnsServers = nic.DnsServers,
                LinkSpeedBps = nic.LinkSpeedBps,
                OperationalStatus = nic.OperationalStatus,
                BytesReceived = nic.BytesReceived,
                BytesSent = nic.BytesSent,
                InterfaceErrors = nic.InterfaceErrors,
                UpdatedAt = now
            });
        }

        // Software replace
        _db.DeviceSoftware.RemoveRange(device.Software);
        foreach (var sw in request.Software)
        {
            _db.DeviceSoftware.Add(new DeviceSoftware
            {
                DeviceId = device.Id,
                Name = sw.Name,
                Version = sw.Version,
                Publisher = sw.Publisher,
                InstallDate = sw.InstallDate,
                UpdatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        return Ok(new { inventoryUpdated = true, softwareCount = request.Software.Count });
    }

    [HttpPost("events")]
    public async Task<IActionResult> IngestEvent([FromBody] CriticalEventIngestRequest request, CancellationToken ct)
    {
        var deviceId = AuthenticatedDeviceId;
        _db.SystemEvents.Add(new SystemEvent
        {
            DeviceId = deviceId,
            Source = request.Source,
            EventId = request.EventId,
            Level = request.Level,
            Message = request.Message,
            OccurredAt = request.OccurredAtUtc
        });

        await _alerts.UpsertAlertAsync(deviceId, $"EVENT_{request.Source.ToUpperInvariant()}",
            AlertSeverity.Critical, $"Critical System Event: {request.Source}", request.Message, ct);

        await _db.SaveChangesAsync(ct);
        return Ok(new { recorded = true });
    }
}
