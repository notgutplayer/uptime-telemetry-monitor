namespace PulseWatch.Application.DTOs;

public sealed record CreateMonitorRequest(
    string Name,
    string Url,
    string Method = "GET",
    int ExpectedStatus = 200,
    int IntervalSeconds = 60,
    int TimeoutMs = 5000,
    int FailureThreshold = 3);

public sealed record UpdateMonitorRequest(
    string Name,
    string Url,
    string Method,
    int ExpectedStatus,
    int IntervalSeconds,
    int TimeoutMs,
    int FailureThreshold,
    bool IsActive);
