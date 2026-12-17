using PulseWatch.Domain.Entities;

namespace PulseWatch.Domain.Services;

public enum IncidentTransitionType
{
    None,
    OpenNew,
    ResolveExisting
}

public sealed record IncidentTransition(IncidentTransitionType Type, Incident? Incident);

/// <summary>
/// Pure domain service implementing anti-flapping incident state transitions.
/// An incident is opened only after reaching <c>failureThreshold</c> consecutive failures,
/// and resolved immediately upon the first successful check.
/// </summary>
public static class IncidentStateEvaluator
{
    public static IncidentTransition Evaluate(
        Guid monitorId,
        bool latestCheckIsUp,
        int consecutiveFailures,
        int failureThreshold,
        Incident? activeIncident,
        string? failureCause,
        DateTimeOffset checkedAt)
    {
        if (latestCheckIsUp)
        {
            if (activeIncident is not null)
            {
                activeIncident.Resolve(checkedAt);
                return new IncidentTransition(IncidentTransitionType.ResolveExisting, activeIncident);
            }

            return new IncidentTransition(IncidentTransitionType.None, null);
        }

        if (activeIncident is null && consecutiveFailures >= Math.Max(1, failureThreshold))
        {
            var opened = Incident.Open(monitorId, checkedAt, failureCause ?? "Endpoint check failed");
            return new IncidentTransition(IncidentTransitionType.OpenNew, opened);
        }

        return new IncidentTransition(IncidentTransitionType.None, null);
    }
}
