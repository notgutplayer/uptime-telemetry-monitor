namespace PulseWatch.Application.DTOs;

public sealed record MonitorMetricsSummaryDto(
    Guid MonitorId,
    DateTimeOffset From,
    DateTimeOffset To,
    int TotalChecks,
    int UpChecks,
    double UptimePercent,
    double? AvgLatencyMs,
    double? P50LatencyMs,
    double? P95LatencyMs,
    double? P99LatencyMs,
    int? MaxLatencyMs,
    string CurrentStatus,
    DateTimeOffset? LatestSslExpiresAt,
    int? SslDaysRemaining);

public sealed record HourlyStatBucketDto(
    DateTimeOffset BucketHour,
    int TotalChecks,
    int UpChecks,
    double UptimePercent,
    double AvgLatencyMs,
    double P50LatencyMs,
    double P95LatencyMs,
    double P99LatencyMs);

public sealed record StateTransitionDto(
    DateTimeOffset CheckedAt,
    bool PreviousIsUp,
    bool CurrentIsUp,
    short? StatusCode,
    int LatencyMs,
    string? ErrorMessage);
