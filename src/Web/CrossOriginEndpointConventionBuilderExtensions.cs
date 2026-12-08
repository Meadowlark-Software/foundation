using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

/// <summary>Lets the pages of other sites read an endpoint's answers.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class CrossOriginEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Lets the pages of the sites in <c>Cors:AllowedOrigins</c> read the answers of the endpoints, such as
    /// <c>api.MapGroup("prices").AllowCrossOrigin()</c>: GET and HEAD only, without the person's cookies, with
    /// <c>Retry-After</c> readable on a 429. With no origin listed, no other site may read them, as without it.
    /// </summary>
    public static TBuilder AllowCrossOrigin<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireCors(CrossOriginSettings.PolicyName);
}
