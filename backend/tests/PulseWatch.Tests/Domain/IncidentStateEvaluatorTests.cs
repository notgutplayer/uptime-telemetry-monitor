using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Services;
using Xunit;

namespace PulseWatch.Tests.Domain;

public sealed class IncidentStateEvaluatorTests
{
    [Fact]
    public void Evaluate_BelowFailureThreshold_DoesNotOpenIncident()
    {
        var transition = IncidentStateEvaluator.Evaluate(
            monitorId: Guid.NewGuid(),
            latestCheckIsUp: false,
            consecutiveFailures: 2,
            failureThreshold: 3,
            activeIncident: null,
            failureCause: "HTTP 503",
            checkedAt: DateTimeOffset.UtcNow);

        Assert.Equal(IncidentTransitionType.None, transition.Type);
        Assert.Null(transition.Incident);
    }

    [Fact]
    public void Evaluate_AtFailureThreshold_OpensNewIncident()
    {
        var monitorId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var transition = IncidentStateEvaluator.Evaluate(
            monitorId: monitorId,
            latestCheckIsUp: false,
            consecutiveFailures: 3,
            failureThreshold: 3,
            activeIncident: null,
            failureCause: "Request timed out",
            checkedAt: now);

        Assert.Equal(IncidentTransitionType.OpenNew, transition.Type);
        Assert.NotNull(transition.Incident);
        Assert.Equal(monitorId, transition.Incident.MonitorId);
        Assert.Equal("Request timed out", transition.Incident.Cause);
        Assert.True(transition.Incident.IsActive);
    }

    [Fact]
    public void Evaluate_RecoveryWithActiveIncident_ResolvesIncident()
    {
        var monitorId = Guid.NewGuid();
        var startedAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        var resolvedAt = DateTimeOffset.UtcNow;
        var active = Incident.Open(monitorId, startedAt, "HTTP 500");

        var transition = IncidentStateEvaluator.Evaluate(
            monitorId: monitorId,
            latestCheckIsUp: true,
            consecutiveFailures: 0,
            failureThreshold: 3,
            activeIncident: active,
            failureCause: null,
            checkedAt: resolvedAt);

        Assert.Equal(IncidentTransitionType.ResolveExisting, transition.Type);
        Assert.NotNull(transition.Incident);
        Assert.False(transition.Incident.IsActive);
        Assert.Equal(resolvedAt, transition.Incident.ResolvedAt);
    }

    [Theory]
    [InlineData("", "https://example.com")]
    [InlineData("Bad URL", "ftp://example.com")]
    [InlineData("Not a URL", "just-text")]
    public void MonitorTarget_Create_InvalidInput_ThrowsArgumentException(string name, string url)
    {
        Assert.Throws<ArgumentException>(() => MonitorTarget.Create(name, url));
    }
}
