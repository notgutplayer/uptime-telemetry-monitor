using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Abstractions;

public interface IAlertChannelRepository
{
    Task<IReadOnlyList<AlertChannel>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AlertChannel>> GetActiveAsync(CancellationToken ct = default);
    Task AddAsync(AlertChannel channel, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
