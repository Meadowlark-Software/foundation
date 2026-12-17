using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that let other sites' pages read endpoint responses.</summary>
public static class CrossOriginEndpointConventionBuilderExtensions
{
    /// <summary>Allows the sites in <c>Cors:AllowedOrigins</c> to read the endpoints' responses.</summary>
    /// <typeparam name="TBuilder">The type of the endpoint convention builder.</typeparam>
    /// <param name="builder">The endpoints to allow.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <remarks>
    /// Only GET and HEAD are allowed, without credentials, and <c>Retry-After</c> is readable on a 429. With no origin
    /// listed, no other site may read the responses.
    /// </remarks>
    public static TBuilder AllowCrossOrigin<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireCors(CrossOriginSettings.PolicyName);
}
