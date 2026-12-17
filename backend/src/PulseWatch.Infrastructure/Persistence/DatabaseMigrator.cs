using System.Reflection;
using Dapper;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class DatabaseMigrator(NpgsqlDataSource dataSource, ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(CancellationToken ct = default)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version    TEXT PRIMARY KEY,
                applied_at TIMESTAMPTZ NOT NULL DEFAULT now()
            );
            """);

        var applied = (await conn.QueryAsync<string>("SELECT version FROM schema_migrations"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var assembly = Assembly.GetExecutingAssembly();
        var migrationResources = assembly.GetManifestResourceNames()
            .Where(name => name.Contains(".Persistence.Migrations.", StringComparison.Ordinal) &&
                           name.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();

        foreach (var resourceName in migrationResources)
        {
            var version = resourceName.Split(".Persistence.Migrations.")[1];
            if (applied.Contains(version))
                continue;

            await using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Embedded migration resource '{resourceName}' not found.");
            using var reader = new StreamReader(stream);
            var sql = await reader.ReadToEndAsync(ct);

            await using var tx = await conn.BeginTransactionAsync(ct);
            logger.LogInformation("Applying database migration {Version}...", version);
            await conn.ExecuteAsync(sql, transaction: tx);
            await conn.ExecuteAsync(
                "INSERT INTO schema_migrations (version) VALUES (@Version)",
                new { Version = version },
                transaction: tx);
            await tx.CommitAsync(ct);
        }

        await EnsureUpcomingPartitionsAsync(conn, ct);
    }

    private static async Task EnsureUpcomingPartitionsAsync(NpgsqlConnection conn, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var nextMonth = today.AddMonths(1);
        await conn.ExecuteAsync(
            "SELECT ensure_check_results_partition(@CurrentDate); SELECT ensure_check_results_partition(@NextMonthDate);",
            new { CurrentDate = today.ToDateTime(TimeOnly.MinValue), NextMonthDate = nextMonth.ToDateTime(TimeOnly.MinValue) });
    }
}
