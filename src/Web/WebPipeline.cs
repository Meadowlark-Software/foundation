using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents the options of the pipeline that <see cref="WebPipelineExtensions.UseWebDefaults(IApplicationBuilder)"/>
/// configures.
/// </summary>
public sealed record WebPipeline
{
    /// <summary>
    /// Gets the content security policy of every response outside <see cref="ApiPrefix"/>. The default is
    /// <see cref="SecurityHeaders.SameOriginPolicy"/>.
    /// </summary>
    public string ContentSecurityPolicy { get; init; } = SecurityHeaders.SameOriginPolicy;

    /// <summary>
    /// Gets the first segment of the API's routes, under which <c>MapApi()</c> maps the API. The default is
    /// <see cref="DefaultApiPrefix"/>.
    /// </summary>
    /// <remarks>
    /// Responses under the prefix carry <see cref="ApiContentSecurityPolicy"/>, and <c>Cache-Control: private, no-store</c>
    /// unless the endpoint uses <c>CacheAnswers</c> or sets <c>Cache-Control</c> itself. A leading or trailing <c>/</c> is
    /// ignored. A service with no API sets it to <see langword="null"/>, so every response carries
    /// <see cref="ContentSecurityPolicy"/> and no added <c>Cache-Control</c>.
    /// </remarks>
    public string? ApiPrefix { get; init; } = DefaultApiPrefix;

    /// <summary>The default API prefix: <c>api</c>.</summary>
    public const string DefaultApiPrefix = "api";

    /// <summary>
    /// Gets how the client's build lays out the pages that <c>MapApi()</c> serves. The default is
    /// <see cref="ClientPageLayout.SinglePageApp"/>.
    /// </summary>
    public ClientPageLayout ClientPages { get; init; } = ClientPageLayout.SinglePageApp;

    /// <summary>
    /// Gets the content security policy of responses under <see cref="ApiPrefix"/>. The default is
    /// <see cref="SecurityHeaders.ApiPolicy"/>.
    /// </summary>
    public string ApiContentSecurityPolicy { get; init; } = SecurityHeaders.ApiPolicy;

    /// <summary>
    /// Gets a value indicating whether the client's built files are served from <c>wwwroot</c>. The default is
    /// <see langword="true"/>.
    /// </summary>
    /// <remarks>An API with no client sets it to <see langword="false"/>, so a request for a file is routed like any other.</remarks>
    public bool ServesClientFiles { get; init; } = true;

    /// <summary>
    /// Gets a value indicating whether JSON and problem responses under <see cref="ApiPrefix"/> are compressed, as
    /// <see cref="WebPipelineExtensions.UseApiCompression"/> does. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// It requires <see cref="ApiPrefix"/>. Set it only for an API in which no response holds a secret, such as a token,
    /// beside data from the request, which compression would let an attacker guess (BREACH).
    /// </remarks>
    public bool CompressApi { get; init; }
}
