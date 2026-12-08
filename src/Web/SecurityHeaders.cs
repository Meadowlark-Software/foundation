using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

/// <summary>Content security policies for <see cref="WebPipelineExtensions.UseSecurityHeaders(IApplicationBuilder, string)"/>.</summary>
public static class SecurityHeaders
{
    /// <summary>
    /// Everything from the site itself: scripts, fonts, images and requests. Styles may be inline, because component
    /// frameworks add style elements at run time. Nothing may frame the site, and forms and the base URL stay on it.
    /// </summary>
    public const string SameOriginPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>
    /// For a static site whose build writes each page's own script and style policy into a <c>&lt;meta&gt;</c>, with a
    /// hash of each script it inlines, as Astro's <c>security.csp</c> does: only what a <c>&lt;meta&gt;</c> cannot carry,
    /// or what holds for every file whether it has one or not. Nothing may frame the site, embed a plugin, or move its
    /// base URL or forms elsewhere. It holds no fetch directive, as a browser enforces both policies, and one here would
    /// block what the page's own allows.
    /// </summary>
    public const string StaticSitePolicy = "frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'self'";

    /// <summary>
    /// For the API's own answers, JSON and problems that are never run or shown as a page: nothing may load from them or
    /// frame them.
    /// </summary>
    public const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'";
}
