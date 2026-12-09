using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>What a <see cref="LoopbackSite"/> registers, how it handles requests, and what it is set up with.</summary>
public sealed class LoopbackSiteOptions
{
    /// <summary>The request pipeline and endpoints, as the service's own start-up sets them up.</summary>
    public required Action<WebApplication> Pipeline { get; init; }

    /// <summary>
    /// The service's registrations, such as <c>AddWebDefaults</c>, run after the settings and logging are in place.
    /// </summary>
    public Action<WebApplicationBuilder>? Register { get; init; }

    /// <summary>The host environment's name; <c>Production</c> unless set, so tests see what people see.</summary>
    public string Environment { get; init; } = "Production";

    /// <summary>
    /// Configuration values, keyed by path such as <c>RateLimits:PermitsPerMinute</c>, added over the defaults, which
    /// include <c>AllowedHosts</c> as <c>127.0.0.1;localhost</c>, the names the site's clients reach it by.
    /// </summary>
    public IReadOnlyDictionary<string, string?> Settings { get; init; } = new Dictionary<string, string?>();

    /// <summary>
    /// Where the site's static files come from, such as an <see cref="EmbeddedFileProvider"/> over a client build
    /// embedded in the test assembly, so no test writes to disk; the content root's <c>wwwroot</c> unless set.
    /// </summary>
    public IFileProvider? WebRoot { get; init; }
}
