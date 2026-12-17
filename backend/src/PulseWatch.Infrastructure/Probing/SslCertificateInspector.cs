using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace PulseWatch.Infrastructure.Probing;

public sealed class SslCertificateInspector
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromHours(1);
    private readonly ConcurrentDictionary<(string Host, int Port), (DateTimeOffset? ExpiresAt, DateTimeOffset CachedAt)> _cache = new();

    public async Task<DateTimeOffset?> GetExpirationAsync(Uri uri, CancellationToken ct)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return null;

        var key = (uri.Host.ToLowerInvariant(), uri.IsDefaultPort ? 443 : uri.Port);
        var now = DateTimeOffset.UtcNow;

        if (_cache.TryGetValue(key, out var cached) && now - cached.CachedAt < CacheTtl)
            return cached.ExpiresAt;

        var expiresAt = await FetchExpirationAsync(key.Item1, key.Item2, ct);
        _cache[key] = (expiresAt, now);
        return expiresAt;
    }

    private static async Task<DateTimeOffset?> FetchExpirationAsync(string host, int port, CancellationToken ct)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));

        try
        {
            using var tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(host, port, timeoutCts.Token);

            DateTimeOffset? expiresAt = null;
            using var sslStream = new SslStream(
                tcpClient.GetStream(),
                leaveInnerStreamOpen: false,
                (_, certificate, _, _) =>
                {
                    if (certificate is not null)
                    {
                        using var x509 = new X509Certificate2(certificate);
                        expiresAt = new DateTimeOffset(x509.NotAfter.ToUniversalTime(), TimeSpan.Zero);
                    }
                    return true;
                });

            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = host
            }, timeoutCts.Token);

            return expiresAt;
        }
        catch
        {
            return null;
        }
    }
}
