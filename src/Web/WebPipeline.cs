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
    /// Whether the client's built files are served from <c>wwwroot</c>; true unless set. An API with no client of its own
    /// sets it false, so a request for a file is routed like any other.
    /// </summary>
    public bool ServesClientFiles { get; init; } = true;
}
