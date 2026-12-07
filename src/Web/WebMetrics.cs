using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The requests the web defaults refused before any endpoint saw them, as metrics on the <see cref="MeterName"/> meter,
/// which <c>AddServiceDefaults</c> exports, by reason: <c>crossSite</c> or <c>unlistedProxy</c>. The rate limiter's own
/// refusals are on ASP.NET's <c>Microsoft.AspNetCore.RateLimiting</c> meter, which it exports too.
/// </summary>
internal sealed class WebMetrics
{
    /// <summary>The meter's name.</summary>
    public const string MeterName = "Meadowlark.Foundation.Web";

    private readonly Counter<long> _refusals;

    /// <param name="meters">The host's meters, which every web host registers; without them, a meter of its own.</param>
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
