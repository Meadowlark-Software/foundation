using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>Maps an API that serves its own client, under the prefix its pipeline names.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ApiEndpointExtensions
{
    /// <summary>Where <c>UseWebDefaults</c> leaves its <see cref="WebPipeline"/> for <see cref="MapApi"/>.</summary>
    internal const string PipelineProperty = "Meadowlark.Foundation.Web.WebPipeline";

    /// <summary>
    /// Maps the group under the <see cref="WebPipeline.ApiPrefix"/> that <c>UseWebDefaults</c> was given, <c>api</c> by
    /// default, for the API's own endpoints, which the caller maps on the group it returns; the session under it, at
    /// <c>&lt;prefix&gt;/session</c>, when <c>AddCookieSignIn</c> was called; and the client's pages for every other path,
    /// laid out as <see cref="WebPipeline.ClientPages"/> says, as
    /// <see cref="ClientEndpointExtensions.MapClientPages(IEndpointRouteBuilder, string, ClientPageLayout)"/> does. A path
    /// under the prefix with no endpoint is a 404, never a page. Every endpoint on the group refuses a request that breaks
    /// its type's data annotations, as <see cref="RequestValidationEndpointConventionBuilderExtensions.ValidateRequests"/> says.
    /// </summary>
    /// <remarks>
    /// The prefix is read from the pipeline, so the security headers, the session and the pages cannot disagree on it: a
    /// page would otherwise answer an API route the client mistyped, and the client would look for its session where
    /// there is none. Conventions added to the group, such as an authorization policy, apply to the session's endpoints too.
    /// </remarks>
    /// <param name="endpoints">The app.</param>
    /// <returns>The group under the API's prefix, to map the API's endpoints on.</returns>
    /// <exception cref="InvalidOperationException">
    /// <c>UseWebDefaults</c> was not called first, or its <see cref="WebPipeline.ApiPrefix"/> is null.
    /// </exception>
    public static RouteGroupBuilder MapApi(this IEndpointRouteBuilder endpoints)
    {
        // CreateApplicationBuilder copies the app's properties, which UseWebDefaults wrote its pipeline into.
        if (!endpoints.CreateApplicationBuilder().Properties.TryGetValue(PipelineProperty, out var value) || value is not WebPipeline pipeline)
        {
            throw new InvalidOperationException("MapApi reads the API's prefix from the pipeline; call app.UseWebDefaults() before it.");
        }

        // UseWebDefaults has already refused a prefix that names no segment.
        var prefix = pipeline.ApiPrefix?.Trim('/')
            ?? throw new InvalidOperationException("MapApi maps the API under WebPipeline.ApiPrefix, which is null; set it to a segment such as \"api\".");

        var api = endpoints.MapGroup(prefix).ValidateRequests();

        // A site no one signs in to has no session to map.
        if (endpoints.ServiceProvider.GetService<SignInSettings>() is not null)
        {
            api.MapSession(SessionEndpointExtensions.SessionSegment);
        }

        endpoints.MapClientPages(prefix, pipeline.ClientPages);
        return api;
    }
}
