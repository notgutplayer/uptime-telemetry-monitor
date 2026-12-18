namespace PulseWatch.Application.DTOs;

public sealed record CreateAlertChannelRequest(string Type, string WebhookUrl);
