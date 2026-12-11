using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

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
    [InlineData("/health")]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task AMissingApiRouteOrFileIsNotFoundRatherThanAPage(string path)
    {
        using var response = await _site.Client.GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(HashedBundle)]
    [InlineData("/_astro/index.DiD7r5gU.js")]
    public async Task AHashedFileIsKeptForAYearAndCompressed(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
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
    public async Task TheFilesCompressedAreTheDefaultsUnlessTheServiceAddsItsOwn()
    {
        var plain = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        var withJson = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());

        plain.AddWebDefaults();
        withJson.AddWebDefaults(web => web with { CompressedFileTypes = [.. web.CompressedFileTypes, "application/json"] });
        await using var plainServices = plain.Services.BuildServiceProvider();
        await using var withJsonServices = withJson.Services.BuildServiceProvider();

        Assert.Equal(WebDefaults.DefaultCompressedFileTypes, plainServices.GetRequiredService<IOptions<ResponseCompressionOptions>>().Value.MimeTypes);
        Assert.Equal([.. WebDefaults.DefaultCompressedFileTypes, "application/json"], withJsonServices.GetRequiredService<IOptions<ResponseCompressionOptions>>().Value.MimeTypes);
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

    [Theory]
    [InlineData("/main-RWNBKTSF.js")]
    [InlineData("/chunk-B-dQ1iEb.js")]
    [InlineData("/media/font-AbCd_123.woff2")]
    [InlineData("/_astro/index.DiD7r5gU.js")]
    [InlineData("/_astro/Layout.B3kH2-xN.css")]
    [InlineData("/_astro/client.svelte.Ab_d-F12.js")]
    [InlineData("/_astro/inter-latin.CqF8xz1a.woff2")]
    public void ANameWithAContentHashIsHashed(string path) => Assert.True(ClientPages.IsHashed(new PathString(path)));

    // Astro names a file with a dot before its hash, which an ordinary name can have too, so a dot counts only in
    // Astro's own folder.
    [Theory]
    [InlineData("/styles.css")]
    [InlineData("/vendor.licenses.js")]
    [InlineData("/scripts/analytic.overview.js")]
    [InlineData("/assets/_astro/index.DiD7r5gU.js")]
    [InlineData("/_astro/nested/index.DiD7r5gU.js")]
    [InlineData("/_astro/index.DiD7r5g.js")]
    [InlineData("/_astro/index.DiD7r5gU.png")]
    [InlineData("/_astro/index.js")]
    [InlineData("/_astro.DiD7r5gU.js")]
    public void AnOrdinaryNameIsNotHashed(string path) => Assert.False(ClientPages.IsHashed(new PathString(path)));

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
