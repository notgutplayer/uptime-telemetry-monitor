using PulseWatch.Application.Abstractions;
using PulseWatch.Application.DTOs;

namespace PulseWatch.Application.Services;

public sealed class AnalyticsService(IAnalyticsRepository analyticsRepository)
{
    public const int MinWindowHours = 1;
    public const int MaxWindowHours = 24 * 90; // 90 days

    public Task<MonitorMetricsSummaryDto> GetSummaryAsync(Guid monitorId, int hours = 24, CancellationToken ct = default)
    {
        var (from, to) = ResolveWindow(hours);
        return analyticsRepository.GetMonitorSummaryAsync(monitorId, from, to, ct);
    }

    public Task<IReadOnlyList<HourlyStatBucketDto>> GetHourlyStatsAsync(Guid monitorId, int hours = 168, CancellationToken ct = default)
    {
        var (from, to) = ResolveWindow(hours);
        return analyticsRepository.GetHourlyStatsAsync(monitorId, from, to, ct);
    }

    public Task<IReadOnlyList<StateTransitionDto>> GetStateTransitionsAsync(
        Guid monitorId,
        int hours = 168,
        int limit = 50,
        CancellationToken ct = default)
    {
        var (from, to) = ResolveWindow(hours);
        var clampedLimit = Math.Clamp(limit, 1, 500);
        return analyticsRepository.GetStateTransitionsAsync(monitorId, from, to, clampedLimit, ct);
    }

    public Task RefreshHourlyStatsAsync(CancellationToken ct = default) =>
        analyticsRepository.RefreshHourlyStatsAsync(ct);

    public static (DateTimeOffset From, DateTimeOffset To) ResolveWindow(int hours, DateTimeOffset? now = null)
    {
        var clampedHours = Math.Clamp(hours, MinWindowHours, MaxWindowHours);
        var to = now ?? DateTimeOffset.UtcNow;
        return (to.AddHours(-clampedHours), to);
    }
}
