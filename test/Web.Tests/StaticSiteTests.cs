using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class StaticSiteTests
{
    private const string NotFoundPage = "the site's own not-found page";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(ClientPageLayout.FilePerPage, "pages", "/", "the home page")]
    [InlineData(ClientPageLayout.FilePerPage, "pages", "/guides/setup", "setup, a page of its own file")]
    [InlineData(ClientPageLayout.FilePerPage, "pages", "/guides/setup/", "setup, a page of its own file")]
    [InlineData(ClientPageLayout.FolderPerPage, "folders", "/", "the home page")]
    [InlineData(ClientPageLayout.FolderPerPage, "folders", "/guides/setup", "setup, a page in its own folder")]
    public async Task APathIsAnsweredWithItsOwnPage(ClientPageLayout layout, string webRoot, string path, string expected)
    {
        await using var site = await StartAsync(layout, webRoot);

        using var response = await site.Client.GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    // A static site has no router to handle an unknown path, so it cannot answer with its index as a single-page app does.
    [Theory]
    [InlineData("/missing")]
    [InlineData("/guides")]
    [InlineData("/guides/setup/more")]
    public async Task APathThatIsNoPageIsAnswered404WithTheSitesOwnPage(string path)
    {
        await using var site = await StartAsync(ClientPageLayout.FilePerPage, "pages");

        using var response = await site.Client.GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(NotFoundPage, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/api/missing")]
    [InlineData("/missing.png")]
    public async Task AMissingApiRouteOrFileIsAProblemRatherThanThePage(string path)
    {
        await using var site = await StartAsync(ClientPageLayout.FilePerPage, "pages");

        using var response = await site.Client.GetAsync(path, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ASiteWithoutANotFoundPageAnswersAProblem()
    {
        await using var site = await StartAsync(ClientPageLayout.FilePerPage, "plain");

        using var response = await site.Client.GetAsync("/missing", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/", SecurityHeaders.StaticSitePolicy)]
    [InlineData("/missing", SecurityHeaders.StaticSitePolicy)]
    [InlineData("/api/items", SecurityHeaders.ApiPolicy)]
    [InlineData("/API/items", SecurityHeaders.ApiPolicy)]
    [InlineData("/api/missing", SecurityHeaders.ApiPolicy)]
    [InlineData("/apiary", SecurityHeaders.StaticSitePolicy)]
    public async Task ThePagesAndTheApiEachCarryTheirOwnPolicy(string path, string policy)
    {
        await using var site = await StartAsync(ClientPageLayout.FilePerPage, "pages");

        using var response = await site.Client.GetAsync(path, Token);

        Assert.Equal(policy, response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    public void AnApiPrefixThatNamesNoSegmentIsRefused(string prefix)
    {
        var app = new ApplicationBuilder(new ServiceCollection().BuildServiceProvider());

        var refused = Assert.Throws<ArgumentException>(() =>
            app.UseSecurityHeaders(SecurityHeaders.StaticSitePolicy, prefix, SecurityHeaders.ApiPolicy));

        Assert.Equal("apiPrefix", refused.ParamName);
    }

    private static async Task<Testing.LoopbackSite> StartAsync(ClientPageLayout layout, string webRoot)
    {
        var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = SecurityHeaders.StaticSitePolicy, ApiPrefix = "api" });
                app.MapGet("/api/items", () => Results.Ok());
                app.MapClientPages("api", layout);
            },
            webRoot: webRoot);
        await site.StartAsync(Token);
        return site;
    }
}
