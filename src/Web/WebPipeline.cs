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
    /// <see cref="ApiContentSecurityPolicy"/> in place of <see cref="ContentSecurityPolicy"/>; null unless set, so every
    /// answer carries <see cref="ContentSecurityPolicy"/>.
    /// </summary>
    public string? ApiPrefix { get; init; }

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
}
