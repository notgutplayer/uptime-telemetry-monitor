namespace PulseWatch.Domain.Entities;

public sealed class AlertChannel
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "discord", "slack"
    };

    public Guid Id { get; init; }
    public string Type { get; set; } = string.Empty;
    public string WebhookUrl { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }

    public static AlertChannel Create(string type, string webhookUrl, DateTimeOffset? now = null)
    {
        if (string.IsNullOrWhiteSpace(type) || !AllowedTypes.Contains(type.Trim()))
            throw new ArgumentException("Alert channel type must be 'discord' or 'slack'.", nameof(type));

        if (!Uri.TryCreate(webhookUrl?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new ArgumentException("WebhookUrl must be a valid absolute HTTP/HTTPS URL.", nameof(webhookUrl));

        return new AlertChannel
        {
            Id = Guid.NewGuid(),
            Type = type.Trim().ToLowerInvariant(),
            WebhookUrl = webhookUrl.Trim(),
            IsActive = true,
            CreatedAt = now ?? DateTimeOffset.UtcNow
        };
    }
}
