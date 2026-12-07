using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ClientPagesTests : IAsyncLifetime
{
    private const string Policy = "default-src 'none'";
    private const string HashedBundle = "/main-RWNBKTSF.js";
    private const string BrowserPage = "rendered in the browser";

    private readonly LoopbackSite _site = WebSite.Create(app =>
    {
        app.UseSecurityHeaders(Policy);
        app.UseClientFiles();
        app.UseRouting();
        app.MapGet("/api/items", () => Results.Ok());
        app.MapGet("/api/text", () => Results.Text("<p>an answer of the API's own</p>", "text/html"));
        app.MapClientPages("api");
    });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Theory]
    [InlineData("/", BrowserPage)]
    [InlineData("/concerts/42", BrowserPage)]
    [InlineData("/privacy", "privacy, prerendered")]
    [InlineData("/privacy/", "privacy, prerendered")]
    public async Task APageIsThePrerenderedOneOrElseTheBrowsersAndIsAlwaysCheckedAgain(string path, string expected)
    {
        using var response = await _site.Client.GetAsync(path, Token);

        Assert.Contains(expected, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Theory]
    [InlineData("/api/missing")]
    [InlineData("/missing-ABCDEFGH.js")]
    public async Task AMissingApiRouteOrFileIsNotFoundRatherThanAPage(string path)
    {
        using var response = await _site.Client.GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AHashedFileIsKeptForAYearAndCompressed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, HashedBundle);
        request.Headers.AcceptEncoding.ParseAdd("br");

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Equal("public, max-age=31536000, immutable", response.Headers.CacheControl?.ToString());
        Assert.Equal("br", Assert.Single(response.Content.Headers.ContentEncoding));
    }

    // Web 0.3.0 compressed only what UseClientFiles served, so the page for a reload or a bookmark went out whole.
    [Theory]
    [InlineData("/")]
    [InlineData("/concerts/42")]
    [InlineData("/privacy")]
    public async Task APageIsCompressed(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.AcceptEncoding.ParseAdd("br");

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("br", Assert.Single(response.Content.Headers.ContentEncoding));
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
    }

    [Fact]
    public async Task AnApiAnswerIsNotCompressed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/text");
        request.Headers.AcceptEncoding.ParseAdd("br");

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task AFileWithoutAHashIsCheckedAgain()
    {
        using var response = await _site.Client.GetAsync("/styles.css", Token);

        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Fact]
    public async Task EveryAnswerCarriesTheBrowserProtectionsEvenANotFound()
    {
        using var response = await _site.Client.GetAsync("/api/missing", Token);

        Assert.Equal(Policy, response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task APageAnswersOnlyGetAndHead(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/concerts/42");

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task APageAnswersHead()
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, "/concerts/42");

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public void ABuildWithoutPrerenderingAnswersWithItsIndex()
    {
        var plain = new EmbeddedFileProvider(typeof(ClientPagesTests).Assembly, $"{typeof(ClientPagesTests).Namespace}.plain");

        Assert.Equal("index.html", ClientPages.PageFor(plain, new PathString("/privacy"))?.Name);
    }

    [Fact]
    public void WithNoBuildThereIsNoPage() =>
        Assert.Null(ClientPages.PageFor(new NullFileProvider(), new PathString("/")));
}
