using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Where a service's pipeline differs from what <see cref="WebPipelineExtensions.UseWebDefaults(IApplicationBuilder)"/>
/// does by default: <c>app.UseWebDefaults(new WebPipeline { ServesClientFiles = false })</c>.
/// </summary>
public sealed record WebPipeline
{
    /// <summary>The content security policy every answer carries; <see cref="SecurityHeaders.SameOriginPolicy"/> unless set.</summary>
    public string ContentSecurityPolicy { get; init; } = SecurityHeaders.SameOriginPolicy;

    /// <summary>
    /// The first segment of the API's routes, such as <c>api</c>, whose answers carry
    /// <see cref="ApiContentSecurityPolicy"/> in place of <see cref="ContentSecurityPolicy"/>, and
    /// <c>Cache-Control: private, no-store</c> unless the endpoint <c>CacheAnswers</c> or sets <c>Cache-Control</c>
    /// itself, and under which <c>MapApi()</c> maps the API; <see cref="DefaultApiPrefix"/> unless set. A leading or
    /// trailing <c>/</c> is ignored. A service with no API sets it null, so every answer carries
    /// <see cref="ContentSecurityPolicy"/> and no <c>Cache-Control</c> the endpoint did not set.
    /// </summary>
    public string? ApiPrefix { get; init; } = DefaultApiPrefix;

    /// <summary>The API's prefix unless one is given: <c>api</c>.</summary>
    public const string DefaultApiPrefix = "api";

    /// <summary>
    /// How the client's build lays out its pages, which <c>MapApi()</c> answers every other path with;
    /// <see cref="ClientPageLayout.SinglePageApp"/> unless set, or <see cref="ClientPageLayout.FilePerPage"/> for a static
    /// site such as Astro's.
    /// </summary>
    public ClientPageLayout ClientPages { get; init; } = ClientPageLayout.SinglePageApp;

    /// <summary>
    /// The content security policy of an answer under <see cref="ApiPrefix"/>, when it is set; <see cref="SecurityHeaders.ApiPolicy"/>
    /// unless set.
    /// </summary>
    public string ApiContentSecurityPolicy { get; init; } = SecurityHeaders.ApiPolicy;

    /// <summary>
    /// Whether the client's built files are served from <c>wwwroot</c>; true unless set. An API with no client of its own
    /// sets it false, so a request for a file is routed like any other.
    /// </summary>
    public bool ServesClientFiles { get; init; } = true;

    /// <summary>
    /// Whether the answers under <see cref="ApiPrefix"/> that are JSON or problems are compressed, with Brotli or gzip
    /// at the fastest level, for a browser that accepts it, as <see cref="WebPipelineExtensions.UseApiCompression"/>
    /// says; false unless set, and true only with <see cref="ApiPrefix"/>. Set it only for an API none of whose answers
    /// holds a secret, such as a token, beside what a request put in the same answer, which compression would let an
    /// attacker guess (BREACH).
    /// </summary>
    public bool CompressApi { get; init; }
}
