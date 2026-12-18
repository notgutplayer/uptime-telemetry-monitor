using PulseWatch.Application.DTOs;

namespace PulseWatch.Application.Abstractions;

public interface IAnalyticsRepository
{
    Task<MonitorMetricsSummaryDto> GetMonitorSummaryAsync(
        Guid monitorId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default);

    Task<IReadOnlyList<HourlyStatBucketDto>> GetHourlyStatsAsync(
        Guid monitorId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default);

    Task<IReadOnlyList<StateTransitionDto>> GetStateTransitionsAsync(
        Guid monitorId,
        DateTimeOffset from,
        DateTimeOffset to,
        int limit,
        CancellationToken ct = default);

    Task RefreshHourlyStatsAsync(CancellationToken ct = default);
}
