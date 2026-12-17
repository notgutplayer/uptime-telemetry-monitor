namespace PulseWatch.Domain.Entities;

public sealed class CheckResult
{
    public long Id { get; init; }
    public Guid MonitorId { get; init; }
    public DateTimeOffset CheckedAt { get; init; }
    public bool IsUp { get; init; }
    public short? StatusCode { get; init; }
    public int LatencyMs { get; init; }
    public DateTimeOffset? SslExpiresAt { get; init; }
    public string? ErrorMessage { get; init; }
}
