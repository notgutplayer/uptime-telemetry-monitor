using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Services;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Probing;

/// <summary>
/// Concurrent background worker using a bounded <see cref="Channel{T}"/>
/// with a producer polling due monitors from PostgreSQL and a pool of worker tasks executing probes.
/// </summary>
public sealed class ProbeWorkerService(
    IServiceScopeFactory scopeFactory,
    IOptions<ProbeWorkerOptions> options,
    ILogger<ProbeWorkerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var cfg = options.Value;
        if (!cfg.Enabled)
        {
            logger.LogInformation("ProbeWorkerService is disabled via configuration.");
            return;
        }

        var maxConcurrency = Math.Max(1, cfg.MaxConcurrency);
        var channel = Channel.CreateBounded<MonitorTarget>(new BoundedChannelOptions(cfg.BatchSize * 2)
        {
            SingleWriter = true,
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        });

        logger.LogInformation(
            "Starting ProbeWorkerService with MaxConcurrency={MaxConcurrency}, PollIntervalMs={PollIntervalMs}.",
            maxConcurrency, cfg.PollIntervalMs);

        var workers = Enumerable.Range(0, maxConcurrency)
            .Select(workerId => RunConsumerAsync(workerId, channel.Reader, stoppingToken))
            .ToArray();

        try
        {
            await RunProducerAsync(channel.Writer, cfg, stoppingToken);
        }
        finally
        {
            channel.Writer.TryComplete();
            await Task.WhenAll(workers);
        }
    }

    private async Task RunProducerAsync(
        ChannelWriter<MonitorTarget> writer,
        ProbeWorkerOptions cfg,
        CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var monitorRepo = scope.ServiceProvider.GetRequiredService<IMonitorRepository>();
                var dueMonitors = await monitorRepo.ClaimDueMonitorsAsync(cfg.BatchSize, DateTimeOffset.UtcNow, ct);

                foreach (var monitor in dueMonitors)
                {
                    await writer.WriteAsync(monitor, ct);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error polling due monitors.");
            }

            try
            {
                await Task.Delay(cfg.PollIntervalMs, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task RunConsumerAsync(
        int workerId,
        ChannelReader<MonitorTarget> reader,
        CancellationToken ct)
    {
        await foreach (var monitor in reader.ReadAllAsync(ct))
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var executor = scope.ServiceProvider.GetRequiredService<CheckExecutionService>();
                var result = await executor.ExecuteAsync(monitor, ct);

                logger.LogDebug(
                    "Worker {WorkerId} probed {MonitorName} ({Url}): Up={IsUp}, Status={StatusCode}, Latency={LatencyMs}ms",
                    workerId, monitor.Name, monitor.Url, result.IsUp, result.StatusCode, result.LatencyMs);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Worker {WorkerId} failed probing monitor {MonitorId}", workerId, monitor.Id);
            }
        }
    }
}
