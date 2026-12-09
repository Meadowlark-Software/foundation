using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web;

/// <summary>Maps the client's pages, served alongside the API from the same origin.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ClientEndpointExtensions
{
    // The service defaults' health paths, /health/live and /health/ready; Web does not reference that package.
    private const string HealthSegment = "health";

    /// <summary>
    /// Answers every path that is not a file or under <paramref name="apiPrefix"/> or <c>health</c> with one of the
    /// client's pages, so a reload or a bookmark works: the page the build prerendered for it, such as
    /// <c>privacy/index.html</c>, else <c>index.csr.html</c> or <c>index.html</c>, which the client's router takes over. A
    /// path under the API or <c>health</c> with no endpoint, or a file the build did not make, is a 404. A page answers only GET and HEAD; any other method is a 404.
    /// A page is compressed when the browser accepts it, as the client's files are: it is one of those files, and holds
    /// nothing from the request. None of these needs a signed-in user, since no page holds anyone's data.
    /// </summary>
    /// <param name="endpoints">The endpoints.</param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    public static IEndpointRouteBuilder MapClientPages(this IEndpointRouteBuilder endpoints, string apiPrefix) =>
        endpoints.MapClientPages(apiPrefix, ClientPageLayout.SinglePageApp);

    /// <summary>
    /// Answers every path that is not a file or under <paramref name="apiPrefix"/> or <c>health</c> with the page <paramref name="layout"/>
    /// gives it, as <see cref="MapClientPages(IEndpointRouteBuilder, string)"/> does for a single-page app. For a static
    /// site, such as Astro's build, a path that is none of its pages is answered 404 with its <c>404.html</c>, or with a
    /// problem when it has none, so a mistyped link still shows the site's own page.
    /// </summary>
    /// <param name="endpoints">The endpoints.</param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    /// <param name="layout">How the client's build lays out its pages.</param>
    /// <remarks>
    /// <c>health</c> is where <c>Meadowlark.Foundation.ServiceDefaults</c> answers its probes, on a port of its own; a probe
    /// pointed at the service's port instead is answered 404, never a page whose 200 would pass it for good.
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
