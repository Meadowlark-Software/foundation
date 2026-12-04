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

    /// <summary>The page a build without prerendering leaves for every route.</summary>
    public const string IndexPage = "index.html";

    /// <summary>
    /// The compressed types: text that shrinks several times over and holds nothing about anyone. JSON is not among them,
    /// because compressing a secret next to something an attacker can put in the same answer (BREACH) gives it away.
    /// </summary>
    public static readonly IReadOnlyList<string> CompressedTypes =
        ["text/html", "text/css", "text/javascript", "application/javascript", "image/svg+xml"];

    private const string Immutable = "public, max-age=31536000, immutable";

    private const string NoCache = "no-cache";

    public static Task SendPageAsync(HttpContext context)
    {
        var files = context.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider;
        var page = PageFor(files, context.Request.Path);
        if (page is null)
        {
            // In development the client's dev server serves the pages, so there is nothing here.
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = NoCache;
        return context.Response.SendFileAsync(page, context.RequestAborted);
    }

    /// <summary>
    /// The prerendered page for the path, such as <c>privacy/index.html</c> for <c>/privacy</c>, else the build's page
    /// for every route; null when the build left neither. Only a plain path of words is looked up, so no request can name
    /// a file outside the pages.
    /// </summary>
    public static IFileInfo? PageFor(IFileProvider files, PathString path)
    {
        var route = path.Value?.Trim('/') ?? "";
        if (PageRoute().IsMatch(route))
        {
            var prerendered = files.GetFileInfo($"{route}/{IndexPage}");
            if (prerendered is { Exists: true, IsDirectory: false })
            {
                return prerendered;
            }
        }

        return new[] { RenderedInBrowserPage, IndexPage }
            .Select(files.GetFileInfo)
            .FirstOrDefault(page => page is { Exists: true, IsDirectory: false });
    }

    /// <summary>A file whose name holds a content hash never changes, so it is kept for a year; any other is asked for again.</summary>
    public static void CacheByName(StaticFileResponseContext context) =>
        context.Context.Response.Headers.CacheControl = HashedName().IsMatch(context.File.Name) ? Immutable : NoCache;

    /// <summary>Words of letters, digits and dashes, separated by single slashes.</summary>
    [GeneratedRegex("^[a-z0-9-]+(/[a-z0-9-]+)*$")]
    private static partial Regex PageRoute();

    /// <summary>A name with a content hash, such as <c>main-RWNBKTSF.js</c> or <c>chunk-B-dQ1iEb.js</c>.</summary>
    [GeneratedRegex(@"-[A-Za-z0-9_-]{8}\.(js|css|woff2?)$")]
    private static partial Regex HashedName();
}
