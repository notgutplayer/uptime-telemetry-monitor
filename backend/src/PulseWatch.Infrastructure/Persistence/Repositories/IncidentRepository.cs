using Dapper;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Persistence.Repositories;

public sealed class IncidentRepository(NpgsqlDataSource dataSource) : IIncidentRepository
{
    private const string SelectColumns = """
        id          AS Id,
        monitor_id  AS MonitorId,
        started_at  AS StartedAt,
        resolved_at AS ResolvedAt,
        cause       AS Cause
        """;

    public async Task<Incident?> GetActiveByMonitorAsync(Guid monitorId, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return await conn.QuerySingleOrDefaultAsync<Incident>(
            $"SELECT {SelectColumns} FROM incidents WHERE monitor_id = @MonitorId AND resolved_at IS NULL",
            new { MonitorId = monitorId });
    }

    public async Task<IReadOnlyList<Incident>> GetRecentAsync(
        Guid? monitorId,
        int limit,
        CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var sql = monitorId.HasValue
            ? $"SELECT {SelectColumns} FROM incidents WHERE monitor_id = @MonitorId ORDER BY started_at DESC LIMIT @Limit"
            : $"SELECT {SelectColumns} FROM incidents ORDER BY started_at DESC LIMIT @Limit";

        var rows = await conn.QueryAsync<Incident>(sql, new { MonitorId = monitorId, Limit = limit });
        return rows.AsList();
    }

    public async Task AddAsync(Incident incident, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            INSERT INTO incidents (id, monitor_id, started_at, resolved_at, cause)
            VALUES (@Id, @MonitorId, @StartedAt, @ResolvedAt, @Cause)
            ON CONFLICT (monitor_id) WHERE resolved_at IS NULL DO NOTHING
            """;
        await conn.ExecuteAsync(sql, incident);
    }

    public async Task ResolveAsync(Guid incidentId, DateTimeOffset resolvedAt, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            UPDATE incidents
            SET resolved_at = @ResolvedAt
            WHERE id = @IncidentId AND resolved_at IS NULL
            """;
        await conn.ExecuteAsync(sql, new { IncidentId = incidentId, ResolvedAt = resolvedAt });
    }
}
