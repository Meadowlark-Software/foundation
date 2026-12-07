using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Logs the cross-site guard's refusals, at most one a minute, each saying how many went unlogged before it, so a page
/// that sends many cannot fill the log. The path and what the browser said are cut short for the same reason.
/// </summary>
internal sealed class CrossSiteRefusalLog
{
    /// <summary>The longest path logged; a longer one is cut and ends in an ellipsis.</summary>
    public const int LongestPath = 200;

    /// <summary>The longest <c>Sec-Fetch-Site</c> logged, longer than any a browser sends.</summary>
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

    public void Refused(string method, string path, string site)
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

        WebLog.CrossSiteRefused(_logger, method, Shorten(path, LongestPath), Shorten(site, LongestSite), unlogged);
    }

    private static string Shorten(string value, int longest) =>
        value.Length <= longest ? value : string.Concat(value.AsSpan(0, longest), "…");
}
