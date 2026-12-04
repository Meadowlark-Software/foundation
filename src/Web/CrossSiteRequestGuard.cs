using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Decides whether a request that changes something came from the site's own pages. A SameSite=Strict cookie still goes
/// with a request from a sibling subdomain, and a POST with no body needs no CORS preflight, so without this a page on
/// another subdomain could send one with the person's cookie.
/// </summary>
/// <remarks>
/// A request without <c>Sec-Fetch-Site</c> passes: it comes from something that is not a browser, which carries no one's
/// cookie unless given it, or from a browser too old to send it, which still has SameSite.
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
