using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Abstractions;

public interface IMonitorRepository
{
    Task<IReadOnlyList<MonitorTarget>> GetAllAsync(CancellationToken ct = default);
    Task<MonitorTarget?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(MonitorTarget monitor, CancellationToken ct = default);
    Task<bool> UpdateAsync(MonitorTarget monitor, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Atomically claims due active monitors and advances their <c>next_check_at</c>
    /// so concurrent workers do not double-probe the same target.
    /// </summary>
    Task<IReadOnlyList<MonitorTarget>> ClaimDueMonitorsAsync(int batchSize, DateTimeOffset now, CancellationToken ct = default);
}
