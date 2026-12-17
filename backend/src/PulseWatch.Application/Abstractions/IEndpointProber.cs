using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Abstractions;

public sealed record ProbeOutcome(
    bool IsUp,
    short? StatusCode,
    int LatencyMs,
    DateTimeOffset? SslExpiresAt,
    string? ErrorMessage);

public interface IEndpointProber
{
    Task<ProbeOutcome> ProbeAsync(MonitorTarget monitor, CancellationToken ct = default);
}
