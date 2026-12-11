using System.Net;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class AnswerCacheTests : IAsyncLifetime
{
    private const string Kept = "/api/kept";
    private const string Missing = "/api/kept-missing";
    private const string Fresh = "/api/fresh";
    private const string KeptFile = "/api/kept-file";
    private const string Moved = "/api/moved";
    private const string OwnCacheControl = "/api/own-cache-control";
    private const string Tools = "https://tools.example.com";
    private const string Charts = "https://charts.example.com";

    private int _answers;

    private readonly LoopbackSite _site;

    public AnswerCacheTests() =>
        _site = WebSite.Create(
            app =>
            {
                // No API prefix, so an answer's Cache-Control is only what the cache and the endpoint set.
                app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = null });
                app.MapGet(Kept, () => TypedResults.Ok(Interlocked.Increment(ref _answers)))
                    .CacheAnswers(TimeSpan.FromMinutes(5))
                    .AllowCrossOrigin();
                app.MapGet(Missing, () => TypedResults.NotFound()).CacheAnswers(TimeSpan.FromMinutes(5));
                app.MapGet(Fresh, () => TypedResults.Ok(Interlocked.Increment(ref _answers)));
                app.MapGet(KeptFile, () => TypedResults.File("kept"u8.ToArray(), "text/plain")).CacheAnswers(TimeSpan.FromMinutes(5));
                app.MapGet(Moved, () => TypedResults.Redirect(Kept)).CacheAnswers(TimeSpan.FromMinutes(5));
                app.MapGet(OwnCacheControl, (HttpContext context) =>
                {
                    context.Response.Headers.CacheControl = "no-cache";
                    return TypedResults.Ok("own");
                }).CacheAnswers(TimeSpan.FromMinutes(5));
            },
            settings: new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = Tools,
                ["Cors:AllowedOrigins:1"] = Charts,
            });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    // The server copies an answer's headers to keep as its body starts, before OnStarting runs, so a Cache-Control set
    // there would be missing from every answer the cache replays.
    [Fact]
    public async Task AKeptAnswerIsReplayedWithTheCacheControlItWasFirstGiven()
    {
        var (first, firstCacheControl, _) = await GetAsync(Kept, origin: null);
        var (second, secondCacheControl, _) = await GetAsync(Kept, origin: null);

        Assert.Equal(first, second);
        Assert.Equal("public, max-age=300", firstCacheControl);
        Assert.Equal("public, max-age=300", secondCacheControl);
    }

    [Fact]
    public async Task EachAllowedOriginHasItsOwnCopyAndNoOtherOriginsHeaders()
    {
        var (tools, _, toolsAllowed) = await GetAsync(Kept, Tools);
        var (charts, _, chartsAllowed) = await GetAsync(Kept, Charts);
        var (toolsAgain, _, toolsAgainAllowed) = await GetAsync(Kept, Tools);
        var (unlisted, _, unlistedAllowed) = await GetAsync(Kept, "https://elsewhere.example.com");
        var (none, _, noneAllowed) = await GetAsync(Kept, origin: null);

        Assert.Equal(Tools, toolsAllowed);
        Assert.Equal(Charts, chartsAllowed);
        Assert.NotEqual(tools, charts);
        Assert.Equal(tools, toolsAgain);
        Assert.Equal(Tools, toolsAgainAllowed);
        Assert.Null(unlistedAllowed);
        Assert.Null(noneAllowed);
        Assert.Equal(unlisted, none);
    }

    [Fact]
    public async Task AnAnswerThatIsNot200IsNotKeptPublicly()
    {
        using var response = await _site.Client.GetAsync(Missing, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual(true, response.Headers.CacheControl?.Public);
    }

    [Fact]
    public async Task AFileTheEndpointAnswersIsKeptPublicly()
    {
        var (_, cacheControl, _) = await GetAsync(KeptFile, origin: null);

        Assert.Equal("public, max-age=300", cacheControl);
    }

    [Fact]
    public async Task ARedirectIsNotKeptPublicly()
    {
        using var response = await _site.ClientKeepingCookies().GetAsync(Moved, Token);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotEqual(true, response.Headers.CacheControl?.Public);
    }

    // Before, CacheAnswers wrote its own header over the one the endpoint set.
    [Fact]
    public async Task AnEndpointsOwnCacheControlIsKept()
    {
        var (_, cacheControl, _) = await GetAsync(OwnCacheControl, origin: null);

        Assert.Equal("no-cache", cacheControl);
    }

    [Fact]
    public async Task AnEndpointThatDoesNotAskIsNeitherKeptNorAllowedCrossOrigin()
    {
        var (first, cacheControl, allowed) = await GetAsync(Fresh, Tools);
        var (second, _, _) = await GetAsync(Fresh, Tools);

        Assert.NotEqual(first, second);
        Assert.Null(cacheControl);
        Assert.Null(allowed);
    }

    [Fact]
    public async Task AnAllowedOriginMayReadWhenToTryAgain()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Kept);
        request.Headers.Add("Origin", Charts);

        using var response = await _site.Client.SendAsync(request, Token);

        Assert.Contains("Retry-After", response.Headers.GetValues("Access-Control-Expose-Headers"));
    }

    [Theory]
    [InlineData("https://tools.example.com/")]
    [InlineData("https://tools.example.com/api")]
    [InlineData("*")]
    [InlineData("https://*.example.com")]
    [InlineData("tools.example.com")]
    [InlineData("ftp://tools.example.com")]
    public void AnOriginNoBrowserSendsStopsTheStart(string origin)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Register(new() { ["Cors:AllowedOrigins:0"] = origin }));

        Assert.Contains("Cors:AllowedOrigins", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://tools.example.com:8443")]
    [InlineData("http://localhost:4321")]
    public void AnOriginWithAPortIsAllowed(string origin) => Register(new() { ["Cors:AllowedOrigins:0"] = origin });

    [Theory]
    [InlineData("OutputCache:SizeLimitMegabytes", "0", "OutputCache:SizeLimitMegabytes must be at least 1")]
    [InlineData("OutputCache:PricesSeconds", "300", "OutputCache:PricesSeconds is not a setting")]
    [InlineData("Cors:Origins:0", Tools, "Cors:Origins is not a setting")]
    public void AnInvalidOrUnknownSettingStopsTheStart(string key, string value, string expected)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Register(new() { [key] = value }));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private static void Register(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddWebDefaults();
    }

    private async Task<(string Body, string? CacheControl, string? AllowedOrigin)> GetAsync(string path, string? origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        using var response = await _site.Client.SendAsync(request, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (
            await response.Content.ReadAsStringAsync(Token),
            response.Headers.CacheControl?.ToString(),
            response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowed) ? allowed.Single() : null);
    }
}
