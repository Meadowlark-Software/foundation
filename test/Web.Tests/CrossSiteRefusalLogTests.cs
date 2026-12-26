using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class CrossSiteRefusalLogTests
{
    private readonly FakeLogger _logger = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void RefusalsWithinAMinuteOfOneLoggedAreCountedInTheNextOne()
    {
        var log = new CrossSiteRefusalLog(_logger, _time);

        log.Refused("POST", "same-site");
        log.Refused("PUT", "same-site");
        log.Refused("PATCH", "same-site");
        _time.Advance(TimeSpan.FromMinutes(1));
        log.Refused("DELETE", "cross-site");

        var logged = _logger.Collector.GetSnapshot();
        Assert.Equal(2, logged.Count);
        Assert.Contains("POST", logged[0].Message, StringComparison.Ordinal);
        Assert.Contains("0 more", logged[0].Message, StringComparison.Ordinal);
        Assert.Contains("DELETE", logged[1].Message, StringComparison.Ordinal);
        Assert.Contains("2 more", logged[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALongSiteIsCutShort()
    {
        var log = new CrossSiteRefusalLog(_logger, _time);

        log.Refused("POST", new string('s', 1000));

        var message = Assert.Single(_logger.Collector.GetSnapshot()).Message;
        Assert.Contains(new string('s', CrossSiteRefusalLog.LongestSite) + "…", message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('s', CrossSiteRefusalLog.LongestSite + 1), message, StringComparison.Ordinal);
    }
}
