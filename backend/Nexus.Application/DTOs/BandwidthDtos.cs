namespace Nexus.Application.DTOs;

public record BandwidthConsumerDto(
    Guid? DeviceId,
    string Hostname,
    string SourceIp,
    long BytesDownloaded,
    long BytesUploaded,
    long TotalBytes,
    long? MonthlyLimitBytes,
    double? QuotaUsedPercent,
    bool IsExempt);

public record BandwidthSummaryDto(
    long TotalDownloadedToday,
    long TotalUploadedToday,
    long TotalDownloadedMonth,
    long TotalUploadedMonth,
    IReadOnlyList<BandwidthConsumerDto> TopConsumers);

public record UpsertDeviceQuotaRequest(
    Guid DeviceId,
    long? DailyLimitBytes,
    long? MonthlyLimitBytes,
    long? SpeedLimitKbps,
    int WarningThresholdPercent = 80,
    int CriticalThresholdPercent = 95,
    string ExceededAction = "Warn",
    bool IsExempt = false);
