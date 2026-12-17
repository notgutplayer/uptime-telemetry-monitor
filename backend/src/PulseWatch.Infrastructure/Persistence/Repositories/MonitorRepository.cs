using Dapper;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Persistence.Repositories;

public sealed class MonitorRepository(NpgsqlDataSource dataSource) : IMonitorRepository
{
    private const string SelectColumns = """
        id                 AS Id,
        name               AS Name,
        url                AS Url,
        method             AS Method,
        expected_status    AS ExpectedStatus,
        interval_seconds   AS IntervalSeconds,
        timeout_ms         AS TimeoutMs,
        failure_threshold  AS FailureThreshold,
        is_active          AS IsActive,
        next_check_at      AS NextCheckAt,
        created_at         AS CreatedAt
        """;

    public async Task<IReadOnlyList<MonitorTarget>> GetAllAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MonitorTarget>(
            $"SELECT {SelectColumns} FROM monitors ORDER BY created_at DESC");
        return rows.AsList();
    }

    public async Task<MonitorTarget?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<MonitorTarget>(
            $"SELECT {SelectColumns} FROM monitors WHERE id = @Id",
            new { Id = id });
    }

    public async Task AddAsync(MonitorTarget monitor, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            INSERT INTO monitors (
                id, name, url, method, expected_status,
                interval_seconds, timeout_ms, failure_threshold,
                is_active, next_check_at, created_at
            ) VALUES (
                @Id, @Name, @Url, @Method, @ExpectedStatus,
                @IntervalSeconds, @TimeoutMs, @FailureThreshold,
                @IsActive, @NextCheckAt, @CreatedAt
            )
            """;
        await conn.ExecuteAsync(sql, monitor);
    }

    public async Task<bool> UpdateAsync(MonitorTarget monitor, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            UPDATE monitors
            SET name = @Name,
                url = @Url,
                method = @Method,
                expected_status = @ExpectedStatus,
                interval_seconds = @IntervalSeconds,
                timeout_ms = @TimeoutMs,
                failure_threshold = @FailureThreshold,
                is_active = @IsActive
            WHERE id = @Id
            """;
        var affected = await conn.ExecuteAsync(sql, monitor);
        return affected > 0;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var affected = await conn.ExecuteAsync("DELETE FROM monitors WHERE id = @Id", new { Id = id });
        return affected > 0;
    }

    public async Task<IReadOnlyList<MonitorTarget>> ClaimDueMonitorsAsync(
        int batchSize,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var sql = $"""
            WITH due AS (
                SELECT id
                FROM monitors
                WHERE is_active = TRUE
                  AND next_check_at <= @Now
                ORDER BY next_check_at ASC
                LIMIT @BatchSize
                FOR UPDATE SKIP LOCKED
            )
            UPDATE monitors m
            SET next_check_at = @Now + make_interval(secs => m.interval_seconds)
            FROM due
            WHERE m.id = due.id
            RETURNING
                m.id                 AS Id,
                m.name               AS Name,
                m.url                AS Url,
                m.method             AS Method,
                m.expected_status    AS ExpectedStatus,
                m.interval_seconds   AS IntervalSeconds,
                m.timeout_ms         AS TimeoutMs,
                m.failure_threshold  AS FailureThreshold,
                m.is_active          AS IsActive,
                m.next_check_at      AS NextCheckAt,
                m.created_at         AS CreatedAt
            """;

        var rows = await conn.QueryAsync<MonitorTarget>(sql, new { BatchSize = batchSize, Now = now });
        return rows.AsList();
    }
}
