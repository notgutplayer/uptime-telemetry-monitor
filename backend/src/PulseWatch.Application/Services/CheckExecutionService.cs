using Microsoft.Extensions.Logging;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Services;

namespace PulseWatch.Application.Services;

public sealed class CheckExecutionService(
    IEndpointProber prober,
    ICheckResultRepository checkResultRepository,
    IIncidentRepository incidentRepository,
    ILogger<CheckExecutionService> logger,
    IAlertDispatcher? alertDispatcher = null)
{
    public async Task<CheckResult> ExecuteAsync(MonitorTarget monitor, CancellationToken ct = default)
    {
        var checkedAt = DateTimeOffset.UtcNow;
        var outcome = await prober.ProbeAsync(monitor, ct);

        var result = new CheckResult
        {
            MonitorId = monitor.Id,
            CheckedAt = checkedAt,
            IsUp = outcome.IsUp,
            StatusCode = outcome.StatusCode,
            LatencyMs = outcome.LatencyMs,
            SslExpiresAt = outcome.SslExpiresAt,
            ErrorMessage = outcome.ErrorMessage
        };

        var id = await checkResultRepository.InsertAsync(result, ct);

        var activeIncident = await incidentRepository.GetActiveByMonitorAsync(monitor.Id, ct);
        var consecutiveFailures = outcome.IsUp
            ? 0
            : await checkResultRepository.CountConsecutiveFailuresAsync(monitor.Id, monitor.FailureThreshold, ct);

        var failureCause = outcome.ErrorMessage
            ?? (outcome.StatusCode.HasValue
                ? $"Unexpected HTTP {outcome.StatusCode.Value} (expected {monitor.ExpectedStatus})"
                : "Endpoint check failed");

        var transition = IncidentStateEvaluator.Evaluate(
            monitorId: monitor.Id,
            latestCheckIsUp: outcome.IsUp,
            consecutiveFailures: consecutiveFailures,
            failureThreshold: monitor.FailureThreshold,
            activeIncident: activeIncident,
            failureCause: failureCause,
            checkedAt: checkedAt);

        switch (transition.Type)
        {
            case IncidentTransitionType.OpenNew when transition.Incident is not null:
                await incidentRepository.AddAsync(transition.Incident, ct);
                logger.LogWarning(
                    "Opened incident {IncidentId} for monitor {MonitorName} ({MonitorId}): {Cause}",
                    transition.Incident.Id, monitor.Name, monitor.Id, transition.Incident.Cause);
                if (alertDispatcher is not null)
                {
                    await alertDispatcher.DispatchAsync(new AlertNotification(
                        AlertEventType.IncidentOpened,
                        monitor.Name,
                        monitor.Url,
                        transition.Incident.Cause,
                        checkedAt), ct);
                }
                break;

            case IncidentTransitionType.ResolveExisting when transition.Incident is not null:
                await incidentRepository.ResolveAsync(transition.Incident.Id, checkedAt, ct);
                logger.LogInformation(
                    "Resolved incident {IncidentId} for monitor {MonitorName} ({MonitorId})",
                    transition.Incident.Id, monitor.Name, monitor.Id);
                if (alertDispatcher is not null)
                {
                    await alertDispatcher.DispatchAsync(new AlertNotification(
                        AlertEventType.IncidentResolved,
                        monitor.Name,
                        monitor.Url,
                        $"Endpoint recovered with HTTP {outcome.StatusCode} ({outcome.LatencyMs}ms).",
                        checkedAt), ct);
                }
                break;
        }

        return new CheckResult
        {
            Id = id,
            MonitorId = result.MonitorId,
            CheckedAt = result.CheckedAt,
            IsUp = result.IsUp,
            StatusCode = result.StatusCode,
            LatencyMs = result.LatencyMs,
            SslExpiresAt = result.SslExpiresAt,
            ErrorMessage = result.ErrorMessage
        };
    }
}
