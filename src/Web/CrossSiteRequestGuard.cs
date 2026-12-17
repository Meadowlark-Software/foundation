using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>Determines whether an unsafe request came from the site's own pages.</summary>
/// <remarks>
/// A SameSite=Strict cookie is still sent from a sibling subdomain, and a POST with no body needs no CORS preflight, so
/// without this check a page on another subdomain could send one with the person's cookie. A request without
/// <c>Sec-Fetch-Site</c> is allowed: it comes from a client that is not a browser, or from an old browser that still
/// enforces SameSite.
/// </remarks>
internal static class CrossSiteRequestGuard
{
    public const string HeaderName = "Sec-Fetch-Site";

    public static bool Allows(HttpRequest request)
    {
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)
            || HttpMethods.IsOptions(request.Method) || HttpMethods.IsTrace(request.Method))
        {
            return true;
        }

        var site = request.Headers[HeaderName];
        return site.Count == 0 || string.Equals(site.ToString(), "same-origin", StringComparison.OrdinalIgnoreCase);
    }
}
