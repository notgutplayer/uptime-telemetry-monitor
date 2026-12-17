using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Abstractions;

public interface IIncidentRepository
{
    Task<Incident?> GetActiveByMonitorAsync(Guid monitorId, CancellationToken ct = default);
    Task<IReadOnlyList<Incident>> GetRecentAsync(Guid? monitorId, int limit, CancellationToken ct = default);
    Task AddAsync(Incident incident, CancellationToken ct = default);
    Task ResolveAsync(Guid incidentId, DateTimeOffset resolvedAt, CancellationToken ct = default);
}
