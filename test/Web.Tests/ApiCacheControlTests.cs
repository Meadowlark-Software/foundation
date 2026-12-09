using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ApiCacheControlTests : IAsyncLifetime
{
    private const string NoStore = "private, no-store";

    private readonly LoopbackSite _site = WebSite.Create(app =>
    {
        app.UseWebDefaults(new WebPipeline { ApiPrefix = "api" });
        var api = app.MapGroup("api");
        api.MapGet("mine", () => TypedResults.Ok("mine"));
        api.MapGet("kept", () => TypedResults.Ok("kept")).CacheAnswers(TimeSpan.FromMinutes(1));
        api.MapGet("own", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-cache";
            return TypedResults.Ok("own");
        });
        app.MapClientPages("api");
    });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Theory]
    [InlineData("/api/mine")]
    [InlineData("/api/missing")]
    public async Task AnApiAnswerThatSaysNothingOfCachingIsNotStored(string path)
    {
        using var answer = await _site.Client.GetAsync(path, Token);

        Assert.Equal(NoStore, CacheControlOf(answer));
    }

    [Theory]
    [InlineData("/api/kept", "public, max-age=60")]
    [InlineData("/api/own", "no-cache")]
    public async Task AnApiAnswerThatSaysHowItMayBeKeptKeepsWhatItSays(string path, string expected)
    {
        using var answer = await _site.Client.GetAsync(path, Token);

        Assert.Equal(expected, CacheControlOf(answer));
    }

    [Fact]
    public async Task AClientsPageIsNotGivenTheApisCacheControl()
    {
        using var page = await _site.Client.GetAsync("/orders", Token);

        Assert.NotEqual(NoStore, CacheControlOf(page));
    }

    /// <summary>The header as the site sent it, which <c>CacheControlHeaderValue</c> would put in an order of its own.</summary>
    private static string? CacheControlOf(HttpResponseMessage answer) =>
        answer.Headers.NonValidated.TryGetValues("Cache-Control", out var values) ? values.ToString() : null;
}
