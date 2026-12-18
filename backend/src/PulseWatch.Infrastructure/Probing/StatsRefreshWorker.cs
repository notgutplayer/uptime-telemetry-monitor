using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Infrastructure.Probing;

/// <summary>
/// Periodically refreshes the <c>monitor_hourly_stats</c> materialized view using
/// non-blocking <c>REFRESH MATERIALIZED VIEW CONCURRENTLY</c>.
/// </summary>
public sealed class StatsRefreshWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ProbeWorkerOptions> options,
    ILogger<StatsRefreshWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RefreshInterval, stoppingToken);
                using var scope = scopeFactory.CreateScope();
                var analyticsRepo = scope.ServiceProvider.GetRequiredService<IAnalyticsRepository>();
                await analyticsRepo.RefreshHourlyStatsAsync(stoppingToken);
                logger.LogDebug("Refreshed monitor_hourly_stats materialized view.");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to refresh monitor_hourly_stats materialized view.");
            }
        }
    }
}
