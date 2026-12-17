using PulseWatch.Application.Abstractions;
using PulseWatch.Application.DTOs;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Services;

public sealed class MonitorService(
    IMonitorRepository monitorRepository,
    ICheckResultRepository checkResultRepository,
    IIncidentRepository incidentRepository)
{
    public Task<IReadOnlyList<MonitorTarget>> GetAllAsync(CancellationToken ct = default) =>
        monitorRepository.GetAllAsync(ct);

    public Task<MonitorTarget?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        monitorRepository.GetByIdAsync(id, ct);

    public async Task<MonitorTarget> CreateAsync(CreateMonitorRequest request, CancellationToken ct = default)
    {
        var monitor = MonitorTarget.Create(
            name: request.Name,
            url: request.Url,
            method: request.Method,
            expectedStatus: request.ExpectedStatus,
            intervalSeconds: request.IntervalSeconds,
            timeoutMs: request.TimeoutMs,
            failureThreshold: request.FailureThreshold);

        await monitorRepository.AddAsync(monitor, ct);
        return monitor;
    }

    public async Task<MonitorTarget?> UpdateAsync(Guid id, UpdateMonitorRequest request, CancellationToken ct = default)
    {
        var existing = await monitorRepository.GetByIdAsync(id, ct);
        if (existing is null)
            return null;

        existing.Update(
            name: request.Name,
            url: request.Url,
            method: request.Method,
            expectedStatus: request.ExpectedStatus,
            intervalSeconds: request.IntervalSeconds,
            timeoutMs: request.TimeoutMs,
            failureThreshold: request.FailureThreshold,
            isActive: request.IsActive);

        await monitorRepository.UpdateAsync(existing, ct);
        return existing;
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        monitorRepository.DeleteAsync(id, ct);

    public Task<IReadOnlyList<CheckResult>> GetRecentChecksAsync(Guid monitorId, int limit = 50, CancellationToken ct = default)
    {
        var clampedLimit = Math.Clamp(limit, 1, 500);
        return checkResultRepository.GetRecentByMonitorAsync(monitorId, clampedLimit, ct);
    }

    public Task<IReadOnlyList<Incident>> GetIncidentsAsync(Guid? monitorId = null, int limit = 50, CancellationToken ct = default)
    {
        var clampedLimit = Math.Clamp(limit, 1, 500);
        return incidentRepository.GetRecentAsync(monitorId, clampedLimit, ct);
    }
}
