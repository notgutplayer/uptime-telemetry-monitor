namespace PulseWatch.Domain.Entities;

public sealed class Incident
{
    public Guid Id { get; init; }
    public Guid MonitorId { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string Cause { get; init; } = string.Empty;

    public bool IsActive => ResolvedAt is null;

    public static Incident Open(Guid monitorId, DateTimeOffset startedAt, string cause) =>
        new()
        {
            Id = Guid.NewGuid(),
            MonitorId = monitorId,
            StartedAt = startedAt,
            Cause = string.IsNullOrWhiteSpace(cause) ? "Endpoint check failed" : cause.Trim()
        };

    public void Resolve(DateTimeOffset resolvedAt)
    {
        if (ResolvedAt is not null)
            return;

        ResolvedAt = resolvedAt;
    }
}
