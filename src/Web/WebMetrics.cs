using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Provides metrics on the <see cref="MeterName"/> meter for requests the web defaults refused before any endpoint, by
/// reason: <c>crossSite</c> or <c>unlistedProxy</c>.
/// </summary>
/// <remarks>
/// <c>AddServiceDefaults</c> exports the meter. The rate limiter's refusals are on ASP.NET's
/// <c>Microsoft.AspNetCore.RateLimiting</c> meter.
/// </remarks>
internal sealed class WebMetrics
{
    /// <summary>The meter's name.</summary>
    public const string MeterName = "Meadowlark.Foundation.Web";

    private readonly Counter<long> _refusals;

    /// <param name="meters">The host's meter factory, or <see langword="null"/> to create a standalone meter.</param>
    public WebMetrics(IMeterFactory? meters = null)
    {
        var meter = meters?.Create(MeterName) ?? new Meter(MeterName);
        _refusals = meter.CreateCounter<long>(
            "meadowlark.web.refusals", "{request}", "Requests the web defaults refused before any endpoint saw them, by reason: crossSite or unlistedProxy.");
    }

    /// <summary>Records a refusal of a cross-site request that would change something.</summary>
    public void CrossSiteRefused() => _refusals.Add(1, new TagList { { "reason", "crossSite" } });

    /// <summary>Records a refusal of a request an unlisted proxy forwarded.</summary>
    public void UnlistedProxyRefused() => _refusals.Add(1, new TagList { { "reason", "unlistedProxy" } });
}
