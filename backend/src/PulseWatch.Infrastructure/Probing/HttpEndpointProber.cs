using System.Diagnostics;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Probing;

public sealed class HttpEndpointProber(
    IHttpClientFactory httpClientFactory,
    SslCertificateInspector sslInspector) : IEndpointProber
{
    public const string HttpClientName = "PulseWatchProber";

    public async Task<ProbeOutcome> ProbeAsync(MonitorTarget monitor, CancellationToken ct = default)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(new HttpMethod(monitor.Method), monitor.Url);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(monitor.TimeoutMs));

        var sw = Stopwatch.StartNew();
        try
        {
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeoutCts.Token);

            sw.Stop();
            var statusCode = (short)response.StatusCode;
            var isUp = statusCode == monitor.ExpectedStatus;
            var sslExpiresAt = await sslInspector.GetExpirationAsync(new Uri(monitor.Url), ct);

            var errorMessage = isUp
                ? null
                : $"Expected HTTP {monitor.ExpectedStatus}, got {statusCode}";

            return new ProbeOutcome(
                IsUp: isUp,
                StatusCode: statusCode,
                LatencyMs: (int)sw.ElapsedMilliseconds,
                SslExpiresAt: sslExpiresAt,
                ErrorMessage: errorMessage);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            sw.Stop();
            return new ProbeOutcome(
                IsUp: false,
                StatusCode: null,
                LatencyMs: (int)sw.ElapsedMilliseconds,
                SslExpiresAt: null,
                ErrorMessage: $"Request timed out after {monitor.TimeoutMs}ms");
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            return new ProbeOutcome(
                IsUp: false,
                StatusCode: null,
                LatencyMs: (int)sw.ElapsedMilliseconds,
                SslExpiresAt: null,
                ErrorMessage: ex.Message);
        }
    }
}
