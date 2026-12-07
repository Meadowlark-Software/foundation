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

        log.Refused("POST", "/first", "same-site");
        log.Refused("POST", "/second", "same-site");
        log.Refused("POST", "/third", "same-site");
        _time.Advance(TimeSpan.FromMinutes(1));
        log.Refused("POST", "/fourth", "cross-site");

        var logged = _logger.Collector.GetSnapshot();
        Assert.Equal(2, logged.Count);
        Assert.Contains("/first", logged[0].Message, StringComparison.Ordinal);
        Assert.Contains("0 more", logged[0].Message, StringComparison.Ordinal);
        Assert.Contains("/fourth", logged[1].Message, StringComparison.Ordinal);
        Assert.Contains("2 more", logged[1].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALongPathAndSiteAreCutShort()
    {
        var log = new CrossSiteRefusalLog(_logger, _time);

        log.Refused("POST", "/" + new string('p', 1000), new string('s', 1000));

        var message = Assert.Single(_logger.Collector.GetSnapshot()).Message;
        Assert.DoesNotContain(new string('p', CrossSiteRefusalLog.LongestPath), message, StringComparison.Ordinal);
        Assert.Contains(new string('p', CrossSiteRefusalLog.LongestPath - 1) + "…", message, StringComparison.Ordinal);
        Assert.Contains(new string('s', CrossSiteRefusalLog.LongestSite) + "…", message, StringComparison.Ordinal);
        Assert.DoesNotContain(new string('s', CrossSiteRefusalLog.LongestSite + 1), message, StringComparison.Ordinal);
    }
}
