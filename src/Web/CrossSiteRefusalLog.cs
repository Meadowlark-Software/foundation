using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Logs the cross-site guard's refusals at most once a minute, with a count of those not logged, and truncates
/// <c>Sec-Fetch-Site</c> so a page cannot fill the log.
/// </summary>
/// <remarks>The path is not logged, because it can hold a secret and the guard runs before the request has a route.</remarks>
internal sealed class CrossSiteRefusalLog
{
    /// <summary>The maximum <c>Sec-Fetch-Site</c> length logged, longer than any a browser sends; a longer one is truncated with an ellipsis.</summary>
    public const int LongestSite = 32;

    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly Lock _gate = new();
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private DateTimeOffset _next = DateTimeOffset.MinValue;
    private int _unlogged;

    public CrossSiteRefusalLog(ILogger logger, TimeProvider time)
    {
        _logger = logger;
        _time = time;
    }

    public void Refused(string method, string site)
    {
        int unlogged;
        lock (_gate)
        {
            var now = _time.GetUtcNow();
            if (now < _next)
            {
                _unlogged++;
                return;
            }

            _next = now + Interval;
            unlogged = _unlogged;
            _unlogged = 0;
        }

        WebLog.CrossSiteRefused(_logger, method, site.Length <= LongestSite ? site : string.Concat(site.AsSpan(0, LongestSite), "…"), unlogged);
    }
}
