using Dapper;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Persistence.Repositories;

public sealed class CheckResultRepository(NpgsqlDataSource dataSource) : ICheckResultRepository
{
    public async Task<long> InsertAsync(CheckResult result, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            INSERT INTO check_results (
                monitor_id, checked_at, is_up, status_code,
                latency_ms, ssl_expires_at, error_message
            ) VALUES (
                @MonitorId, @CheckedAt, @IsUp, @StatusCode,
                @LatencyMs, @SslExpiresAt, @ErrorMessage
            )
            RETURNING id
            """;
        return await conn.ExecuteScalarAsync<long>(sql, result);
    }

    public async Task<IReadOnlyList<CheckResult>> GetRecentByMonitorAsync(
        Guid monitorId,
        int limit,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            SELECT
                id              AS Id,
                monitor_id      AS MonitorId,
                checked_at      AS CheckedAt,
                is_up           AS IsUp,
                status_code     AS StatusCode,
                latency_ms      AS LatencyMs,
                ssl_expires_at  AS SslExpiresAt,
                error_message   AS ErrorMessage
            FROM check_results
            WHERE monitor_id = @MonitorId
            ORDER BY checked_at DESC
            LIMIT @Limit
            """;
        var rows = await conn.QueryAsync<CheckResult>(sql, new { MonitorId = monitorId, Limit = limit });
        return rows.AsList();
    }

    public async Task<int> CountConsecutiveFailuresAsync(
        Guid monitorId,
        int maxLookback,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            SELECT is_up
            FROM check_results
            WHERE monitor_id = @MonitorId
            ORDER BY checked_at DESC
            LIMIT @MaxLookback
            """;

        var recentStates = await conn.QueryAsync<bool>(sql, new { MonitorId = monitorId, MaxLookback = maxLookback });
        var consecutiveFailures = 0;
        foreach (var isUp in recentStates)
        {
            if (isUp)
                break;
            consecutiveFailures++;
        }

        return consecutiveFailures;
    }
}
