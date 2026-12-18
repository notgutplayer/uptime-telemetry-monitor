using PulseWatch.Application.Abstractions;
using PulseWatch.Application.DTOs;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Application.Services;

public sealed class AlertService(
    IAlertChannelRepository channelRepository,
    IAlertDispatcher dispatcher)
{
    public Task<IReadOnlyList<AlertChannel>> GetAllAsync(CancellationToken ct = default) =>
        channelRepository.GetAllAsync(ct);

    public async Task<AlertChannel> CreateAsync(CreateAlertChannelRequest request, CancellationToken ct = default)
    {
        var channel = AlertChannel.Create(request.Type, request.WebhookUrl);
        await channelRepository.AddAsync(channel, ct);
        return channel;
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default) =>
        channelRepository.DeleteAsync(id, ct);

    public Task SendTestAsync(CancellationToken ct = default) =>
        dispatcher.DispatchAsync(new AlertNotification(
            EventType: AlertEventType.Test,
            MonitorName: "PulseWatch Test",
            MonitorUrl: "https://pulsewatch.local",
            Message: "Test notification from PulseWatch telemetry monitor.",
            Timestamp: DateTimeOffset.UtcNow), ct);
}
