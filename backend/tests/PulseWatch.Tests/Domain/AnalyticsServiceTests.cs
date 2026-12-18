using PulseWatch.Application.Services;
using Xunit;

namespace PulseWatch.Tests.Domain;

public sealed class AnalyticsServiceTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-10, 1)]
    [InlineData(24, 24)]
    [InlineData(99999, AnalyticsService.MaxWindowHours)]
    public void ResolveWindow_ClampsHoursWithinValidBounds(int requestedHours, int expectedHours)
    {
        var anchor = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

        var (from, to) = AnalyticsService.ResolveWindow(requestedHours, anchor);

        Assert.Equal(anchor, to);
        Assert.Equal(anchor.AddHours(-expectedHours), from);
    }
}
