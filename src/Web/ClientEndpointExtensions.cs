using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web;

/// <summary>Maps the client's pages, served alongside the API from the same origin.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ClientEndpointExtensions
{
    /// <summary>
    /// Answers every path that is not a file or under <paramref name="apiPrefix"/> with one of the client's pages, so a
    /// reload or a bookmark works: the page the build prerendered for it, such as <c>privacy/index.html</c>, else
    /// <c>index.csr.html</c> or <c>index.html</c>, which the client's router takes over. A path under the API with no
    /// endpoint, or a file the build did not make, is a 404. A page answers only GET and HEAD; any other method is a 404.
    /// A page is compressed when the browser accepts it, as the client's files are: it is one of those files, and holds
    /// nothing from the request. None of these needs a signed-in user, since no page holds anyone's data.
    /// </summary>
    /// <param name="endpoints">The endpoints.</param>
    /// <param name="apiPrefix">The first segment of the API's routes, such as <c>api</c>.</param>
    public static IEndpointRouteBuilder MapClientPages(this IEndpointRouteBuilder endpoints, string apiPrefix)
    {
        var pages = endpoints.CreateApplicationBuilder();
        pages.UseResponseCompression();
        pages.Run(ClientPages.SendPageAsync);
        endpoints.MapFallback(pages.Build())
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]))
            .AllowAnonymous();
        endpoints.MapFallback($"{apiPrefix.Trim('/')}/{{**path}}", () => Results.NotFound()).AllowAnonymous();
        endpoints.MapFallback("{**path:file}", () => Results.NotFound()).AllowAnonymous();
        return endpoints;
    }
}
