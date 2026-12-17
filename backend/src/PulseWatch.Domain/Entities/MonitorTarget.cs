namespace PulseWatch.Domain.Entities;

public sealed class MonitorTarget
{
    private static readonly HashSet<string> AllowedMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        "GET", "HEAD", "POST", "PUT"
    };

    public Guid Id { get; init; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Method { get; set; } = "GET";
    public int ExpectedStatus { get; set; } = 200;
    public int IntervalSeconds { get; set; } = 60;
    public int TimeoutMs { get; set; } = 5000;
    public int FailureThreshold { get; set; } = 3;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset NextCheckAt { get; set; }
    public DateTimeOffset CreatedAt { get; init; }

    public static MonitorTarget Create(
        string name,
        string url,
        string method = "GET",
        int expectedStatus = 200,
        int intervalSeconds = 60,
        int timeoutMs = 5000,
        int failureThreshold = 3,
        DateTimeOffset? now = null)
    {
        Validate(name, url, method, expectedStatus, intervalSeconds, timeoutMs, failureThreshold);

        var timestamp = now ?? DateTimeOffset.UtcNow;
        return new MonitorTarget
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            Url = url.Trim(),
            Method = method.Trim().ToUpperInvariant(),
            ExpectedStatus = expectedStatus,
            IntervalSeconds = intervalSeconds,
            TimeoutMs = timeoutMs,
            FailureThreshold = failureThreshold,
            IsActive = true,
            NextCheckAt = timestamp,
            CreatedAt = timestamp
        };
    }

    public void Update(
        string name,
        string url,
        string method,
        int expectedStatus,
        int intervalSeconds,
        int timeoutMs,
        int failureThreshold,
        bool isActive)
    {
        Validate(name, url, method, expectedStatus, intervalSeconds, timeoutMs, failureThreshold);

        Name = name.Trim();
        Url = url.Trim();
        Method = method.Trim().ToUpperInvariant();
        ExpectedStatus = expectedStatus;
        IntervalSeconds = intervalSeconds;
        TimeoutMs = timeoutMs;
        FailureThreshold = failureThreshold;
        IsActive = isActive;
    }

    private static void Validate(
        string name,
        string url,
        string method,
        int expectedStatus,
        int intervalSeconds,
        int timeoutMs,
        int failureThreshold)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Monitor name is required.", nameof(name));

        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Url must be a valid absolute HTTP or HTTPS URI.", nameof(url));

        if (string.IsNullOrWhiteSpace(method) || !AllowedMethods.Contains(method.Trim()))
            throw new ArgumentException("Method must be one of: GET, HEAD, POST, PUT.", nameof(method));

        if (expectedStatus is < 100 or > 599)
            throw new ArgumentException("ExpectedStatus must be a valid HTTP status code (100-599).", nameof(expectedStatus));

        if (intervalSeconds is < 5 or > 86400)
            throw new ArgumentException("IntervalSeconds must be between 5 and 86400.", nameof(intervalSeconds));

        if (timeoutMs is < 100 or > 60000)
            throw new ArgumentException("TimeoutMs must be between 100 and 60000.", nameof(timeoutMs));

        if (failureThreshold is < 1 or > 20)
            throw new ArgumentException("FailureThreshold must be between 1 and 20.", nameof(failureThreshold));
    }
}
