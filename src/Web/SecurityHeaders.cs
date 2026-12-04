namespace Meadowlark.Foundation.Web;

/// <summary>Content security policies for <see cref="WebPipelineExtensions.UseSecurityHeaders"/>.</summary>
public static class SecurityHeaders
{
    /// <summary>
    /// Everything from the site itself: scripts, fonts, images and requests. Styles may be inline, because component
    /// frameworks add style elements at run time. Nothing may frame the site, and forms and the base URL stay on it.
    /// </summary>
    public const string SameOriginPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; font-src 'self'; img-src 'self' data:; " +
        "connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
}
