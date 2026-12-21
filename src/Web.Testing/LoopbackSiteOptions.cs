using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>Represents the registrations, pipeline and settings of a <see cref="LoopbackSite"/>.</summary>
public sealed class LoopbackSiteOptions
{
    /// <summary>Gets the action that sets up the request pipeline and endpoints, as the service's startup does.</summary>
    public required Action<WebApplication> Pipeline { get; init; }

    /// <summary>
    /// Gets the action that registers the service's services, such as <c>AddWebDefaults</c>. It runs after the settings and
    /// logging are configured.
    /// </summary>
    public Action<WebApplicationBuilder>? Register { get; init; }

    /// <summary>Gets the host environment's name. The default is <c>Production</c>, so tests see what users see.</summary>
    public string Environment { get; init; } = "Production";

    /// <summary>
    /// Gets the configuration values, keyed by path such as <c>RateLimits:PermitsPerMinute</c>, that override the defaults.
    /// The default is empty.
    /// </summary>
    /// <remarks>The defaults set <c>AllowedHosts</c> to <c>127.0.0.1;localhost</c>, the names the site's clients use.</remarks>
    public IReadOnlyDictionary<string, string?> Settings { get; init; } = new Dictionary<string, string?>();

    /// <summary>
    /// Gets the provider of the site's static files, such as an <see cref="EmbeddedFileProvider"/> over a client build
    /// embedded in the test assembly. The default is <see langword="null"/>, which uses the content root's <c>wwwroot</c>.
    /// </summary>
    public IFileProvider? WebRoot { get; init; }

    /// <summary>
    /// Gets a value indicating whether the site maps a test sign-in at <see cref="LoopbackSite.TestSignInPath"/>, for
    /// <see cref="LoopbackSite.ClientSignedInAsAsync"/>. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// The sign-in signs in anyone who asks, through the app's default sign-in scheme, such as the session cookie
    /// <c>AddCookieSignIn</c> registers, so the requests that follow run through the service's own authentication. It is
    /// left out of the OpenAPI document.
    /// </remarks>
    public bool TestSignIn { get; init; }
}
