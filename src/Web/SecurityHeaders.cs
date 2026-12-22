using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Provides content security policies for <see cref="WebPipelineExtensions.UseSecurityHeaders(IApplicationBuilder, string)"/>.
/// </summary>
public static class SecurityHeaders
{
    /// <summary>
    /// A policy that allows scripts, fonts, images, and requests only from the site itself, except <c>data:</c> images and
    /// inline styles, which component frameworks add at run time. Nothing may frame the site, and forms and the base URL
    /// stay on it.
    /// </summary>
    public const string SameOriginPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>
    /// A policy for a static site whose build writes each page's policy into a <c>&lt;meta&gt;</c>, as Astro's
    /// <c>security.csp</c> does. Nothing may frame the site, embed a plugin, or move its base URL or forms elsewhere.
    /// </summary>
    /// <remarks>
    /// It holds only what a <c>&lt;meta&gt;</c> cannot carry, and no fetch directive, because a browser enforces both
    /// policies and one here would block what the page's own allows.
    /// </remarks>
    public const string StaticSitePolicy = "frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'self'";

    /// <summary>A policy for API responses, which are never shown as a page: nothing may load from them or frame them.</summary>
    public const string ApiPolicy = "default-src 'none'; frame-ancestors 'none'";
}
