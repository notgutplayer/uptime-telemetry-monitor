using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Abstractions;

public interface ICheckResultRepository
{
    Task<long> InsertAsync(CheckResult result, CancellationToken ct = default);
    Task<IReadOnlyList<CheckResult>> GetRecentByMonitorAsync(Guid monitorId, int limit, CancellationToken ct = default);
    Task<int> CountConsecutiveFailuresAsync(Guid monitorId, int maxLookback, CancellationToken ct = default);
}
