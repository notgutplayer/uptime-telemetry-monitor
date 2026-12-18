using PulseWatch.Domain.Entities;
using Xunit;

namespace PulseWatch.Tests.Domain;

public sealed class AlertChannelTests
{
    [Theory]
    [InlineData("discord", "https://discord.com/api/webhooks/123/abc")]
    [InlineData("SLACK", "https://hooks.slack.com/services/T00/B00/XXX")]
    public void Create_ValidChannel_NormalizesType(string type, string url)
    {
        var channel = AlertChannel.Create(type, url);

        Assert.Equal(type.ToLowerInvariant(), channel.Type);
        Assert.Equal(url, channel.WebhookUrl);
        Assert.True(channel.IsActive);
    }

    [Theory]
    [InlineData("email", "https://example.com/hook")]
    [InlineData("discord", "not-a-url")]
    [InlineData("", "https://discord.com/api/webhooks/123/abc")]
    public void Create_InvalidChannel_ThrowsArgumentException(string type, string url)
    {
        Assert.Throws<ArgumentException>(() => AlertChannel.Create(type, url));
    }
}
