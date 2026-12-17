using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that map an API and its client under the pipeline's prefix.</summary>
public static class ApiEndpointExtensions
{
    /// <summary>The application property in which <c>UseWebDefaults</c> stores its <see cref="WebPipeline"/>.</summary>
    internal const string PipelineProperty = "Meadowlark.Foundation.Web.WebPipeline";

    /// <summary>
    /// Maps a route group for the API under <see cref="WebPipeline.ApiPrefix"/>, the session endpoints under it, and the
    /// client's pages for every other path.
    /// </summary>
    /// <param name="endpoints">The app.</param>
    /// <returns>The route group under the API's prefix, on which to map the API's endpoints.</returns>
    /// <exception cref="InvalidOperationException">
    /// <c>UseWebDefaults</c> was not called first, or its <see cref="WebPipeline.ApiPrefix"/> is <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The session is mapped at <c>&lt;prefix&gt;/session</c> when <c>AddCookieSignIn</c> was called. The pages are laid out
    /// as <see cref="WebPipeline.ClientPages"/> says, as
    /// <see cref="ClientEndpointExtensions.MapClientPages(IEndpointRouteBuilder, string, ClientPageLayout)"/> does; a path
    /// under the prefix with no endpoint is a 404, never a page. Every endpoint on the group validates requests, as
    /// <see cref="RequestValidationEndpointConventionBuilderExtensions.ValidateRequests"/> does.
    /// </para>
    /// <para>
    /// The prefix is read from the pipeline so the security headers, the session, and the pages agree on it. Conventions
    /// added to the group, such as an authorization policy, apply to the session's endpoints too.
    /// </para>
    /// <para>
    /// With cookie sign-in, the session's GET returns <c>{ "name", "roles" }</c>, the roles sorted, and its DELETE ends the
    /// session and answers 204, even when no one is signed in.
    /// </para>
    /// </remarks>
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
