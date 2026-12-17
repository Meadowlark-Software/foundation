using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web;

/// <summary>Provides the selection of the client's page for a request, and the browser caching of its files.</summary>
internal static partial class ClientPages
{
    /// <summary>The page a prerendering build writes for every route it did not prerender.</summary>
    public const string RenderedInBrowserPage = "index.csr.html";

    /// <summary>The page a build without prerendering writes for every route, and a static site's page for <c>/</c>.</summary>
    public const string IndexPage = "index.html";

    /// <summary>The page a static site's build writes for a path that matches no page.</summary>
    public const string NotFoundPage = "404.html";

    /// <summary>The content types of the client's files that are compressed.</summary>
    public static readonly IReadOnlyList<string> CompressedTypes =
        ["text/html", "text/css", "text/javascript", "application/javascript", "image/svg+xml"];

    private const string Immutable = "public, max-age=31536000, immutable";

    private const string NoCache = "no-cache";

    public static RequestDelegate Sender(ClientPageLayout layout) => context => SendPageAsync(context, layout);

    private static Task SendPageAsync(HttpContext context, ClientPageLayout layout)
    {
        var files = context.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider;
        var page = PageFor(files, context.Request.Path, layout);
        if (page is null && layout is not ClientPageLayout.SinglePageApp)
        {
            page = Existing(files, NotFoundPage);
            context.Response.StatusCode = StatusCodes.Status404NotFound;
        }

        if (page is null)
        {
            // In development the client's dev server serves the pages, so there is nothing here; a static site without
            // a page of its own for a 404 is answered with a problem.
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = NoCache;
        return context.Response.SendFileAsync(page, context.RequestAborted);
    }

    /// <summary>
    /// Gets the page for <paramref name="path"/> in <paramref name="layout"/>, or <see langword="null"/> if there is none.
    /// </summary>
    /// <remarks>
    /// For a single-page app, this is the prerendered page, such as <c>privacy/index.html</c> for <c>/privacy</c>, otherwise
    /// the build's page for every route. Only a plain path of words is looked up, so no request can name a file outside
    /// the pages.
    /// </remarks>
    public static IFileInfo? PageFor(IFileProvider files, PathString path, ClientPageLayout layout = ClientPageLayout.SinglePageApp)
    {
        var route = path.Value?.Trim('/') ?? "";
        if (layout is ClientPageLayout.SinglePageApp)
        {
            return (PageRoute().IsMatch(route) ? Existing(files, $"{route}/{IndexPage}") : null)
                ?? Existing(files, RenderedInBrowserPage)
                ?? Existing(files, IndexPage);
        }

        if (route.Length == 0)
        {
            return Existing(files, IndexPage);
        }

        if (!StaticPageRoute().IsMatch(route))
        {
            return null;
        }

        return Existing(files, layout is ClientPageLayout.FilePerPage ? $"{route}.html" : $"{route}/{IndexPage}");
    }

    /// <summary>Sets a file's <c>Cache-Control</c>: a year for a file named by its content hash; otherwise <c>no-cache</c>.</summary>
    public static void CacheByName(StaticFileResponseContext context) =>
        context.Context.Response.Headers.CacheControl = IsHashed(context.Context.Request.Path) ? Immutable : NoCache;

    /// <summary>
    /// Determines whether the file at <paramref name="path"/> is named by its content hash: after a dash anywhere, as
    /// Angular and Vite name files, or after a dot in Astro's <c>_astro</c> folder only.
    /// </summary>
    /// <remarks>A dot is trusted only there, since elsewhere a name such as <c>vendor.licenses.js</c> can be ordinary.</remarks>
    public static bool IsHashed(PathString path)
    {
        var value = path.Value ?? "";
        return DashHashedName().IsMatch(value) || AstroHashedName().IsMatch(value);
    }

    private static IFileInfo? Existing(IFileProvider files, string name) =>
        files.GetFileInfo(name) is { Exists: true, IsDirectory: false } file ? file : null;

    /// <summary>Matches words of lowercase letters, digits, and dashes, separated by single slashes.</summary>
    [GeneratedRegex("^[a-z0-9-]+(/[a-z0-9-]+)*$")]
    private static partial Regex PageRoute();

    /// <summary>
    /// Matches words of letters, digits, dashes, and underscores, separated by single slashes, such as
    /// <c>guides/Getting_Started</c>; never a dot, so never <c>..</c>.
    /// </summary>
    [GeneratedRegex("^[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*$")]
    private static partial Regex StaticPageRoute();

    /// <summary>Matches a name with a content hash, such as <c>main-RWNBKTSF.js</c> or <c>chunk-B-dQ1iEb.js</c>.</summary>
    [GeneratedRegex(@"-[A-Za-z0-9_-]{8}\.(js|css|woff2?)$")]
    private static partial Regex DashHashedName();

    /// <summary>
    /// Matches a file directly in the root <c>_astro</c> folder, named with a dot and a content hash, such as
    /// <c>/_astro/index.DiD7r5gU.js</c>.
    /// </summary>
    [GeneratedRegex(@"^/_astro/[^/]+\.[A-Za-z0-9_-]{8}\.(js|css|woff2?)$")]
    private static partial Regex AstroHashedName();
}
