using System.Net;
using System.Text.Json;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ApiMappingTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("api")]
    [InlineData("/api/")]
    public async Task OnePrefixMapsTheApiItsSessionAndTheClientsPagesForEverythingElse(string prefix)
    {
        await using var site = ApiSite(prefix);
        await site.StartAsync(Token);

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(site, HttpMethod.Get, "/api/open"));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(site, HttpMethod.Get, "/api/orders"));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(site, HttpMethod.Get, "/api/session"));
        Assert.Equal(HttpStatusCode.NoContent, await StatusOfAsync(site, HttpMethod.Delete, "/api/session"));
        Assert.Equal(HttpStatusCode.NotFound, await StatusOfAsync(site, HttpMethod.Get, "/api/missing"));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(site, HttpMethod.Get, "/orders/17"));
    }

    [Fact]
    public async Task TheDocumentTagsTheSessionAsOneNotWithTheAssemblysName()
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                app.MapOpenApi().AllowAnonymous();
                app.MapApi();
            },
            register: builder =>
            {
                builder.AddCookieSignIn();
                builder.Services.AddOpenApi();
            });
        await site.StartAsync(Token);

        var document = await site.Client.GetFromJsonAsync<JsonElement>("/openapi/v1.json", Token);

        var session = document.GetProperty("paths").GetProperty("/api/session").GetProperty("get");
        Assert.Equal(["Session"], session.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    public void AnEmptyPrefixIsRefusedAsItWouldTakeEveryPage(string prefix)
    {
        var exception = Assert.Throws<ArgumentException>(() => ApiSite(prefix));

        Assert.Contains("does not name a segment", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AServiceWithNoApiPrefixHasNoApiToMap()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebSite.Create(app =>
        {
            app.UseWebDefaults(new WebPipeline { ApiPrefix = null });
            app.MapApi();
        }));

        Assert.Contains("Set it to a segment", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheApiIsMappedOnlyAfterThePipelineNamesItsPrefix()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebSite.Create(app => app.MapApi()));

        Assert.Contains("Call app.UseWebDefaults() before MapApi", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutSignInTheApiIsMappedWithNoSessionAndItsPagesLaidOutAsAsked()
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ClientPages = ClientPageLayout.FilePerPage });
                app.MapApi().MapGet("open", () => TypedResults.Ok());
            });
        await site.StartAsync(Token);

        using var open = await site.Client.GetAsync("/api/open", Token);
        using var session = await site.Client.GetAsync("/api/session", Token);

        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, session.StatusCode);
    }

    [Fact]
    public async Task WithNoPrefixGivenTheApiIsUnderApiAndItsAnswersAreTheApis()
    {
        await using var site = WebSite.Create(app =>
        {
            app.UseWebDefaults();
            app.MapApi().MapGet("open", () => TypedResults.Ok());
        });
        await site.StartAsync(Token);

        using var open = await site.Client.GetAsync("/api/open", Token);

        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal(SecurityHeaders.ApiPolicy, open.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("no-store, private", open.Headers.CacheControl?.ToString());
    }

    private static LoopbackSite ApiSite(string prefix) =>
        WebSite.Create(
            app =>
            {
                app.UseWebDefaults(new WebPipeline { ApiPrefix = prefix });
                var api = app.MapApi();
                api.MapGet("open", () => TypedResults.Ok()).AllowAnonymous();
                api.MapGet("orders", () => TypedResults.Ok(Array.Empty<string>()));
            },
            register: builder => builder.AddCookieSignIn());

    private static async Task<HttpStatusCode> StatusOfAsync(LoopbackSite site, HttpMethod method, string path)
    {
        using var request = new HttpRequestMessage(method, path);
        using var response = await site.Client.SendAsync(request, Token);
        return response.StatusCode;
    }
}
