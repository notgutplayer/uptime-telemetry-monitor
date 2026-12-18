using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PulseWatch.Domain.Entities;
using PulseWatch.Infrastructure.Persistence;
using PulseWatch.Infrastructure.Persistence.Repositories;
using Testcontainers.PostgreSql;
using Xunit;

namespace PulseWatch.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class PostgresAnalyticsTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("pulsewatch_analytics_test")
        .WithUsername("pulsewatch")
        .WithPassword("pulsewatch")
        .Build();

    private NpgsqlDataSource _dataSource = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        _dataSource = NpgsqlDataSource.Create(_postgres.GetConnectionString());

        var migrator = new DatabaseMigrator(_dataSource, NullLogger<DatabaseMigrator>.Instance);
        await migrator.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _dataSource.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task AnalyticsQueries_ComputePercentilesTransitionsAndHourlyMaterializedView()
    {
        var monitorRepo = new MonitorRepository(_dataSource);
        var checkRepo = new CheckResultRepository(_dataSource);
        var analyticsRepo = new AnalyticsRepository(_dataSource);

        var monitor = MonitorTarget.Create("Analytics API", "https://api.example.com/v1");
        await monitorRepo.AddAsync(monitor);

        var baseTime = DateTimeOffset.UtcNow.AddMinutes(-30);
        // Sequence: UP (50ms), UP (100ms), DOWN (500ms), DOWN (600ms), UP (80ms)
        var samples = new (int OffsetMin, bool IsUp, short Status, int Latency, string? Err)[]
        {
            (0,  true,  200, 50,  null),
            (5,  true,  200, 100, null),
            (10, false, 503, 500, "HTTP 503"),
            (15, false, 503, 600, "HTTP 503"),
            (20, true,  200, 80,  null)
        };

        foreach (var s in samples)
        {
            await checkRepo.InsertAsync(new CheckResult
            {
                MonitorId = monitor.Id,
                CheckedAt = baseTime.AddMinutes(s.OffsetMin),
                IsUp = s.IsUp,
                StatusCode = s.Status,
                LatencyMs = s.Latency,
                SslExpiresAt = DateTimeOffset.UtcNow.AddDays(45),
                ErrorMessage = s.Err
            });
        }

        var from = baseTime.AddMinutes(-5);
        var to = DateTimeOffset.UtcNow.AddMinutes(5);

        // 1. Summary with exact SLA and percentile_cont
        var summary = await analyticsRepo.GetMonitorSummaryAsync(monitor.Id, from, to);
        Assert.Equal(5, summary.TotalChecks);
        Assert.Equal(3, summary.UpChecks);
        Assert.Equal(60.0, summary.UptimePercent);
        Assert.Equal(100.0, summary.P50LatencyMs);
        Assert.Equal(600, summary.MaxLatencyMs);
        Assert.Equal("Up", summary.CurrentStatus);
        Assert.NotNull(summary.SslDaysRemaining);

        // 2. Window function LAG() state transitions: UP->DOWN at +10m, DOWN->UP at +20m
        var transitions = await analyticsRepo.GetStateTransitionsAsync(monitor.Id, from, to, 10);
        Assert.Equal(2, transitions.Count);
        Assert.False(transitions[0].PreviousIsUp);
        Assert.True(transitions[0].CurrentIsUp);
        Assert.True(transitions[1].PreviousIsUp);
        Assert.False(transitions[1].CurrentIsUp);

        // 3. REFRESH MATERIALIZED VIEW CONCURRENTLY + hourly rollup read
        await analyticsRepo.RefreshHourlyStatsAsync();
        var hourly = await analyticsRepo.GetHourlyStatsAsync(monitor.Id, from, to);
        Assert.NotEmpty(hourly);
        Assert.Equal(5, hourly.Sum(h => h.TotalChecks));
        Assert.Equal(3, hourly.Sum(h => h.UpChecks));
    }
}
