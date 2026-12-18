namespace PulseWatch.Application.Abstractions;

public enum AlertEventType
{
    IncidentOpened,
    IncidentResolved,
    SslExpiring,
    Test
}

public sealed record AlertNotification(
    AlertEventType EventType,
    string MonitorName,
    string MonitorUrl,
    string Message,
    DateTimeOffset Timestamp);

public interface IAlertDispatcher
{
    Task DispatchAsync(AlertNotification notification, CancellationToken ct = default);
}
