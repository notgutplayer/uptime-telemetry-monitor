using Dapper;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Persistence.Repositories;

public sealed class AlertChannelRepository(NpgsqlDataSource dataSource) : IAlertChannelRepository
{
    private const string SelectColumns = """
        id          AS Id,
        type        AS Type,
        webhook_url AS WebhookUrl,
        is_active   AS IsActive,
        created_at  AS CreatedAt
        """;

    public async Task<IReadOnlyList<AlertChannel>> GetAllAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<AlertChannel>(
            $"SELECT {SelectColumns} FROM alert_channels ORDER BY created_at DESC");
        return rows.AsList();
    }

    public async Task<IReadOnlyList<AlertChannel>> GetActiveAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<AlertChannel>(
            $"SELECT {SelectColumns} FROM alert_channels WHERE is_active = TRUE ORDER BY created_at DESC");
        return rows.AsList();
    }

    public async Task AddAsync(AlertChannel channel, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        const string sql = """
            INSERT INTO alert_channels (id, type, webhook_url, is_active, created_at)
            VALUES (@Id, @Type, @WebhookUrl, @IsActive, @CreatedAt)
            """;
        await conn.ExecuteAsync(sql, channel);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        var affected = await conn.ExecuteAsync("DELETE FROM alert_channels WHERE id = @Id", new { Id = id });
        return affected > 0;
    }
}
