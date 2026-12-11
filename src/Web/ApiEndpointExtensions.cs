using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web;

/// <summary>Maps an API that serves its own client, with its prefix said once.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ApiEndpointExtensions
{
    /// <summary>
    /// Maps the group under <paramref name="prefix"/>, such as <c>api</c>, for the API's own endpoints, which the caller
    /// maps on the group it returns; the session under it, as <see cref="SessionEndpointExtensions.MapSession"/> maps
    /// <c>&lt;prefix&gt;/session</c>, when <c>AddCookieSignIn</c> was called; and the client's pages for every other path, as
    /// <see cref="ClientEndpointExtensions.MapClientPages(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder, string)"/> does. A path under the prefix with no endpoint is a 404, never a
    /// page. Every endpoint on the group refuses a request that breaks its type's data annotations, as
    /// <see cref="RequestValidationEndpointConventionBuilderExtensions.ValidateRequests"/> says.
    /// </summary>
    /// <remarks>
    /// The three must agree on the prefix, or a page would answer an API route the client mistyped, and the client would
    /// look for its session where there is none. A service that needs them apart calls the other two itself. Conventions
    /// added to the group, such as an authorization policy, apply to the session's endpoints too.
    /// </remarks>
    /// <param name="endpoints">The app.</param>
    /// <param name="prefix">The first segment of the API's routes, such as <c>api</c>; a leading or trailing <c>/</c> is ignored.</param>
    /// <returns>The group under <paramref name="prefix"/>, to map the API's endpoints on.</returns>
    /// <exception cref="ArgumentException"><paramref name="prefix"/> is empty, so the API would take every path.</exception>
    public static RouteGroupBuilder MapApi(this IEndpointRouteBuilder endpoints, string prefix) =>
        endpoints.MapApi(prefix, ClientPageLayout.SinglePageApp);

    /// <summary>
    /// Maps the API as <see cref="MapApi(IEndpointRouteBuilder, string)"/> does under <see cref="WebPipeline.DefaultApiPrefix"/>,
    /// <c>api</c>, the prefix <see cref="WebPipeline"/> takes unless told otherwise.
    /// </summary>
    /// <param name="endpoints">The app.</param>
    /// <returns>The group under <c>api</c>, to map the API's endpoints on.</returns>
    public static RouteGroupBuilder MapApi(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapApi(WebPipeline.DefaultApiPrefix);

    /// <summary>
    /// Maps the API as <see cref="MapApi(IEndpointRouteBuilder, string)"/> does, with the client's pages laid out as
    /// <paramref name="layout"/> says, such as <see cref="ClientPageLayout.FilePerPage"/> for a static site.
    /// </summary>
    /// <param name="endpoints">The app.</param>
    /// <param name="prefix">The first segment of the API's routes, such as <c>api</c>; a leading or trailing <c>/</c> is ignored.</param>
    /// <param name="layout">How the client's built pages are laid out.</param>
    /// <returns>The group under <paramref name="prefix"/>, to map the API's endpoints on.</returns>
    /// <exception cref="ArgumentException"><paramref name="prefix"/> is empty, so the API would take every path.</exception>
    public static RouteGroupBuilder MapApi(this IEndpointRouteBuilder endpoints, string prefix, ClientPageLayout layout)
    {
        var trimmed = prefix.Trim('/');
        if (trimmed.Length == 0)
        {
            throw new ArgumentException($"The API's prefix must name a segment, such as \"api\", not \"{prefix}\", which would take every path from the client's pages.", nameof(prefix));
        }

        var api = endpoints.MapGroup(trimmed).ValidateRequests();

        // A site no one signs in to has no session to map; MapSession would refuse it.
        if (endpoints.ServiceProvider.GetService<SignInSettings>() is not null)
        {
            api.MapSession(SessionEndpointExtensions.SessionSegment);
        }

        endpoints.MapClientPages(trimmed, layout);
        return api;
    }
}
