using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that map the client's pages, served from the same origin as the API.</summary>
public static class ClientEndpointExtensions
{
    // The service defaults' health paths, /health/live and /health/ready; Web does not reference that package.
    private const string HealthSegment = "health";

    /// <summary>
    /// Maps every path that is not a file, or under <paramref name="apiPrefix"/> or <c>health</c>, to a single-page app's
    /// page, so a reload or a bookmark works.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    /// <returns>The <paramref name="endpoints"/>, for chaining.</returns>
    /// <remarks>
    /// The page is the one the build prerendered for the path, such as <c>privacy/index.html</c>, otherwise
    /// <c>index.csr.html</c> or <c>index.html</c>. A path under the API or <c>health</c> with no endpoint, a missing file,
    /// or a method other than GET or HEAD is a 404. Pages are compressed when the browser accepts it, and allow anonymous
    /// requests, since no page holds anyone's data.
    /// </remarks>
    public static IEndpointRouteBuilder MapClientPages(this IEndpointRouteBuilder endpoints, string apiPrefix) =>
        endpoints.MapClientPages(apiPrefix, ClientPageLayout.SinglePageApp);

    /// <summary>
    /// Maps every path that is not a file, or under <paramref name="apiPrefix"/> or <c>health</c>, to the page that
    /// <paramref name="layout"/> gives it, as <see cref="MapClientPages(IEndpointRouteBuilder, string)"/> does.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    /// <param name="layout">The layout of the pages in the client's build.</param>
    /// <returns>The <paramref name="endpoints"/>, for chaining.</returns>
    /// <remarks>
    /// For a static site, a path that matches no page is answered 404 with the site's <c>404.html</c>, or with a problem
    /// if it has none. <c>Meadowlark.Foundation.ServiceDefaults</c> answers its health probes under <c>health</c> on a
    /// separate port, so a probe sent to the service's port gets a 404, never a page's 200.
    /// </remarks>
    public static IEndpointRouteBuilder MapClientPages(this IEndpointRouteBuilder endpoints, string apiPrefix, ClientPageLayout layout)
    {
        var pages = endpoints.CreateApplicationBuilder();
        pages.UseResponseCompression();
        pages.Run(ClientPages.Sender(layout));
        endpoints.MapFallback(pages.Build())
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
            .AllowAnonymous();
        endpoints.MapFallback($"{apiPrefix.Trim('/')}/{{**path}}", () => Results.NotFound()).AllowAnonymous();
        endpoints.MapFallback($"{HealthSegment}/{{**path}}", () => Results.NotFound()).AllowAnonymous();
        endpoints.MapFallback("{**path:file}", () => Results.NotFound()).AllowAnonymous();
        return endpoints;
    }
}
