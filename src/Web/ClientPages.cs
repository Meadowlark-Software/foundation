using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web;

/// <summary>Which of the client's built files answers a request, and how long a browser may keep it.</summary>
internal static partial class ClientPages
{
    /// <summary>The page a build with prerendering leaves for every route it did not prerender.</summary>
    public const string RenderedInBrowserPage = "index.csr.html";

    /// <summary>The page a build without prerendering leaves for every route, and a static site's page for <c>/</c>.</summary>
    public const string IndexPage = "index.html";

    /// <summary>The page a static site's build writes for a path that is none of its pages.</summary>
    public const string NotFoundPage = "404.html";

    /// <summary>
    /// The types of the client's files that are compressed: text that shrinks several times over.
    /// </summary>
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
    /// The page <paramref name="layout"/> gives the path. For a single-page app, the prerendered page, such as
    /// <c>privacy/index.html</c> for <c>/privacy</c>, else the build's page for every route; for a static site, the path's
    /// own page. Null when the build left none. Only a plain path of words is looked up, so no request can name a file
    /// outside the pages.
    /// </summary>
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

    /// <summary>A file whose name holds a content hash never changes, so it is kept for a year; any other is asked for again.</summary>
    public static void CacheByName(StaticFileResponseContext context) =>
        context.Context.Response.Headers.CacheControl = IsHashed(context.Context.Request.Path) ? Immutable : NoCache;

    /// <summary>
    /// Whether the file at <paramref name="path"/> is named by its content: a dash and the hash anywhere, as Angular and
    /// Vite name a file, or, only in Astro's own <c>_astro</c> folder, a dot and the hash, as Astro does. A dot is
    /// trusted only there, since elsewhere a dotted name such as <c>vendor.licenses.js</c> can be an ordinary one.
    /// </summary>
    public static bool IsHashed(PathString path)
    {
        var value = path.Value ?? "";
        return DashHashedName().IsMatch(value) || AstroHashedName().IsMatch(value);
    }

    private static IFileInfo? Existing(IFileProvider files, string name) =>
        files.GetFileInfo(name) is { Exists: true, IsDirectory: false } file ? file : null;

    /// <summary>Words of letters, digits and dashes, separated by single slashes.</summary>
    [GeneratedRegex("^[a-z0-9-]+(/[a-z0-9-]+)*$")]
    private static partial Regex PageRoute();

    /// <summary>
    /// Words of letters of either case, digits, dashes and underscores, separated by single slashes: the names a static
    /// site's build gives its pages, such as <c>guides/Getting_Started</c>, and never a dot, so never <c>..</c>.
    /// </summary>
    [GeneratedRegex("^[A-Za-z0-9_-]+(/[A-Za-z0-9_-]+)*$")]
    private static partial Regex StaticPageRoute();

    /// <summary>A name with a content hash, such as <c>main-RWNBKTSF.js</c> or <c>chunk-B-dQ1iEb.js</c>.</summary>
    [GeneratedRegex(@"-[A-Za-z0-9_-]{8}\.(js|css|woff2?)$")]
    private static partial Regex DashHashedName();

    /// <summary>
    /// A file directly in Astro's <c>_astro</c> folder at the root, named with a dot and a content hash, such as
    /// <c>/_astro/index.DiD7r5gU.js</c> or <c>/_astro/Layout.B3kH2-xN.css</c>.
    /// </summary>
    [GeneratedRegex(@"^/_astro/[^/]+\.[A-Za-z0-9_-]{8}\.(js|css|woff2?)$")]
    private static partial Regex AstroHashedName();
}
