using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Services;
using PulseWatch.Domain.Entities;
using PulseWatch.Infrastructure.Persistence;
using PulseWatch.Infrastructure.Persistence.Repositories;
using Testcontainers.PostgreSql;
using Xunit;

namespace PulseWatch.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class PostgresRepositoryTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("pulsewatch_test")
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
    public async Task ClaimDueMonitors_AdvancesNextCheckAt_AndPreventsDoubleClaim()
    {
        var repo = new MonitorRepository(_dataSource);
        var now = DateTimeOffset.UtcNow;
        var monitor = MonitorTarget.Create("GitHub API", "https://api.github.com", intervalSeconds: 60, now: now.AddSeconds(-10));
        await repo.AddAsync(monitor);

        var firstClaim = await repo.ClaimDueMonitorsAsync(10, now);
        var secondClaim = await repo.ClaimDueMonitorsAsync(10, now);

        Assert.Single(firstClaim);
        Assert.Equal(monitor.Id, firstClaim[0].Id);
        Assert.True(firstClaim[0].NextCheckAt > now);
        Assert.Empty(secondClaim);
    }

    [Fact]
    public async Task CheckExecutionService_OpensIncidentAtThreshold_AndResolvesOnRecovery()
    {
        var monitorRepo = new MonitorRepository(_dataSource);
        var checkRepo = new CheckResultRepository(_dataSource);
        var incidentRepo = new IncidentRepository(_dataSource);

        var monitor = MonitorTarget.Create("Payment API", "https://example.com/health", failureThreshold: 3);
        await monitorRepo.AddAsync(monitor);

        var prober = new FakeProber();
        var executor = new CheckExecutionService(
            prober,
            checkRepo,
            incidentRepo,
            NullLogger<CheckExecutionService>.Instance);

        // 2 consecutive failures -> below threshold, no incident yet
        prober.NextOutcome = new ProbeOutcome(false, 503, 120, null, "HTTP 503");
        await executor.ExecuteAsync(monitor);
        await executor.ExecuteAsync(monitor);
        Assert.Null(await incidentRepo.GetActiveByMonitorAsync(monitor.Id));

        // 3rd failure -> opens incident
        await executor.ExecuteAsync(monitor);
        var opened = await incidentRepo.GetActiveByMonitorAsync(monitor.Id);
        Assert.NotNull(opened);
        Assert.True(opened.IsActive);

        // Recovery -> resolves incident
        prober.NextOutcome = new ProbeOutcome(true, 200, 45, DateTimeOffset.UtcNow.AddDays(60), null);
        await executor.ExecuteAsync(monitor);
        Assert.Null(await incidentRepo.GetActiveByMonitorAsync(monitor.Id));

        var history = await incidentRepo.GetRecentAsync(monitor.Id, 10);
        Assert.Single(history);
        Assert.False(history[0].IsActive);
        Assert.NotNull(history[0].ResolvedAt);
    }

    private sealed class FakeProber : IEndpointProber
    {
        public ProbeOutcome NextOutcome { get; set; } = new(true, 200, 20, null, null);
        public Task<ProbeOutcome> ProbeAsync(MonitorTarget monitor, CancellationToken ct = default) =>
            Task.FromResult(NextOutcome);
    }
}
