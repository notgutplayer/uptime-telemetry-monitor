using Dapper;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.DTOs;

namespace PulseWatch.Infrastructure.Persistence.Repositories;

public sealed class AnalyticsRepository(NpgsqlDataSource dataSource) : IAnalyticsRepository
{
    public async Task<MonitorMetricsSummaryDto> GetMonitorSummaryAsync(
        Guid monitorId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        // Uses covering B-Tree index (monitor_id, checked_at DESC) INCLUDE (latency_ms, is_up)
        // enabling Index-Only Scans + partition pruning on checked_at.
        const string metricsSql = """
            SELECT
                COUNT(*)::INT AS TotalChecks,
                COUNT(*) FILTER (WHERE is_up)::INT AS UpChecks,
                ROUND(AVG(latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS AvgLatencyMs,
                ROUND(percentile_cont(0.50) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS P50LatencyMs,
                ROUND(percentile_cont(0.95) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS P95LatencyMs,
                ROUND(percentile_cont(0.99) WITHIN GROUP (ORDER BY latency_ms)::NUMERIC, 2)::DOUBLE PRECISION AS P99LatencyMs,
                MAX(latency_ms)::INT AS MaxLatencyMs
            FROM check_results
            WHERE monitor_id = @MonitorId
              AND checked_at >= @From
              AND checked_at <= @To
            """;

        const string latestSql = """
            SELECT
                is_up          AS IsUp,
                ssl_expires_at AS SslExpiresAt
            FROM check_results
            WHERE monitor_id = @MonitorId
            ORDER BY checked_at DESC
            LIMIT 1
            """;

        var agg = await conn.QuerySingleAsync<AggRow>(metricsSql, new { MonitorId = monitorId, From = from, To = to });
        var latest = await conn.QuerySingleOrDefaultAsync<LatestRow>(latestSql, new { MonitorId = monitorId });

        var uptimePercent = agg.TotalChecks == 0
            ? 0.0
            : Math.Round((double)agg.UpChecks / agg.TotalChecks * 100.0, 3);

        var currentStatus = latest is null
            ? "Unknown"
            : (latest.IsUp ? "Up" : "Down");

        int? sslDaysRemaining = latest?.SslExpiresAt is { } expiresAt
            ? (int)Math.Floor((expiresAt - DateTimeOffset.UtcNow).TotalDays)
            : null;

        return new MonitorMetricsSummaryDto(
            MonitorId: monitorId,
            From: from,
            To: to,
            TotalChecks: agg.TotalChecks,
            UpChecks: agg.UpChecks,
            UptimePercent: uptimePercent,
            AvgLatencyMs: agg.AvgLatencyMs,
            P50LatencyMs: agg.P50LatencyMs,
            P95LatencyMs: agg.P95LatencyMs,
            P99LatencyMs: agg.P99LatencyMs,
            MaxLatencyMs: agg.MaxLatencyMs,
            CurrentStatus: currentStatus,
            LatestSslExpiresAt: latest?.SslExpiresAt,
            SslDaysRemaining: sslDaysRemaining);
    }

    public async Task<IReadOnlyList<HourlyStatBucketDto>> GetHourlyStatsAsync(
        Guid monitorId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        const string sql = """
            SELECT
                bucket_hour     AS BucketHour,
                total_checks    AS TotalChecks,
                up_checks       AS UpChecks,
                CASE
                    WHEN total_checks = 0 THEN 0.0
                    ELSE ROUND((up_checks::NUMERIC / total_checks) * 100.0, 3)::DOUBLE PRECISION
                END             AS UptimePercent,
                avg_latency_ms  AS AvgLatencyMs,
                p50_latency_ms  AS P50LatencyMs,
                p95_latency_ms  AS P95LatencyMs,
                p99_latency_ms  AS P99LatencyMs
            FROM monitor_hourly_stats
            WHERE monitor_id = @MonitorId
              AND bucket_hour >= date_trunc('hour', @From)
              AND bucket_hour <= date_trunc('hour', @To)
            ORDER BY bucket_hour ASC
            """;

        var rows = await conn.QueryAsync<HourlyRow>(sql, new { MonitorId = monitorId, From = from, To = to });
        return rows.Select(r => new HourlyStatBucketDto(
            r.BucketHour,
            r.TotalChecks,
            r.UpChecks,
            r.UptimePercent,
            r.AvgLatencyMs,
            r.P50LatencyMs,
            r.P95LatencyMs,
            r.P99LatencyMs)).ToList();
    }

    public async Task<IReadOnlyList<StateTransitionDto>> GetStateTransitionsAsync(
        Guid monitorId,
        DateTimeOffset from,
        DateTimeOffset to,
        int limit,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        // Uses SQL window function LAG() to detect exact UP <-> DOWN state transitions
        const string sql = """
            WITH ordered AS (
                SELECT
                    checked_at,
                    is_up,
                    LAG(is_up) OVER (ORDER BY checked_at ASC) AS prev_is_up,
                    status_code,
                    latency_ms,
                    error_message
                FROM check_results
                WHERE monitor_id = @MonitorId
                  AND checked_at >= @From
                  AND checked_at <= @To
            )
            SELECT
                checked_at    AS CheckedAt,
                prev_is_up    AS PreviousIsUp,
                is_up         AS CurrentIsUp,
                status_code   AS StatusCode,
                latency_ms    AS LatencyMs,
                error_message AS ErrorMessage
            FROM ordered
            WHERE prev_is_up IS NOT NULL
              AND prev_is_up <> is_up
            ORDER BY checked_at DESC
            LIMIT @Limit
            """;

        var rows = await conn.QueryAsync<TransitionRow>(
            sql,
            new { MonitorId = monitorId, From = from, To = to, Limit = limit });
        return rows.Select(r => new StateTransitionDto(
            r.CheckedAt,
            r.PreviousIsUp,
            r.CurrentIsUp,
            r.StatusCode,
            r.LatencyMs,
            r.ErrorMessage)).ToList();
    }

    public async Task RefreshHourlyStatsAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await conn.ExecuteAsync("REFRESH MATERIALIZED VIEW CONCURRENTLY monitor_hourly_stats;");
    }

    private sealed class AggRow
    {
        public int TotalChecks { get; init; }
        public int UpChecks { get; init; }
        public double? AvgLatencyMs { get; init; }
        public double? P50LatencyMs { get; init; }
        public double? P95LatencyMs { get; init; }
        public double? P99LatencyMs { get; init; }
        public int? MaxLatencyMs { get; init; }
    }

    private sealed class LatestRow
    {
        public bool IsUp { get; init; }
        public DateTimeOffset? SslExpiresAt { get; init; }
    }

    private sealed class HourlyRow
    {
        public DateTimeOffset BucketHour { get; init; }
        public int TotalChecks { get; init; }
        public int UpChecks { get; init; }
        public double UptimePercent { get; init; }
        public double AvgLatencyMs { get; init; }
        public double P50LatencyMs { get; init; }
        public double P95LatencyMs { get; init; }
        public double P99LatencyMs { get; init; }
    }

    private sealed class TransitionRow
    {
        public DateTimeOffset CheckedAt { get; init; }
        public bool PreviousIsUp { get; init; }
        public bool CurrentIsUp { get; init; }
        public short? StatusCode { get; init; }
        public int LatencyMs { get; init; }
        public string? ErrorMessage { get; init; }
    }
}
