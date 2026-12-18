using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Notifications;

public sealed class WebhookAlertDispatcher(
    IAlertChannelRepository channelRepository,
    IHttpClientFactory httpClientFactory,
    ILogger<WebhookAlertDispatcher> logger) : IAlertDispatcher
{
    public const string HttpClientName = "PulseWatchWebhooks";

    public async Task DispatchAsync(AlertNotification notification, CancellationToken ct = default)
    {
        var channels = await channelRepository.GetActiveAsync(ct);
        if (channels.Count == 0)
            return;

        var client = httpClientFactory.CreateClient(HttpClientName);

        foreach (var channel in channels)
        {
            try
            {
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

                var payload = BuildPayload(channel, notification);
                using var response = await client.PostAsJsonAsync(channel.WebhookUrl, payload, timeoutCts.Token);
                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning(
                        "Webhook delivery to {ChannelType} ({ChannelId}) returned HTTP {StatusCode}.",
                        channel.Type, channel.Id, (int)response.StatusCode);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed delivering alert to {ChannelType} ({ChannelId}).", channel.Type, channel.Id);
            }
        }
    }

    private static object BuildPayload(AlertChannel channel, AlertNotification notification)
    {
        var (title, colorHex) = notification.EventType switch
        {
            AlertEventType.IncidentOpened => ($"🔴 Incident Opened: {notification.MonitorName}", 0xEF4444),
            AlertEventType.IncidentResolved => ($"🟢 Incident Resolved: {notification.MonitorName}", 0x22C55E),
            AlertEventType.SslExpiring => ($"⚠️ SSL Expiring Soon: {notification.MonitorName}", 0xF59E0B),
            _ => ($"ℹ️ PulseWatch Test: {notification.MonitorName}", 0x3B82F6)
        };

        if (string.Equals(channel.Type, "discord", StringComparison.OrdinalIgnoreCase))
        {
            return new
            {
                embeds = new[]
                {
                    new
                    {
                        title,
                        description = notification.Message,
                        color = colorHex,
                        fields = new[]
                        {
                            new { name = "Target", value = notification.MonitorUrl, inline = true },
                            new { name = "Time (UTC)", value = notification.Timestamp.ToString("u"), inline = true }
                        }
                    }
                }
            };
        }

        // Slack incoming webhook payload
        return new
        {
            text = $"*{title}*\n{notification.Message}\nTarget: {notification.MonitorUrl} | Time: `{notification.Timestamp:u}`"
        };
    }
}
