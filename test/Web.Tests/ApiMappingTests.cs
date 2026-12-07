using System.Net;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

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

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    public void AnEmptyPrefixIsRefusedAsItWouldTakeEveryPage(string prefix)
    {
        var exception = Assert.Throws<ArgumentException>(() => ApiSite(prefix));

        Assert.Contains("must name a segment", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheApiWithoutSignInIsRefused()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebSite.Create(app => app.MapApi("api")));

        Assert.Contains("builder.AddCookieSignIn()", exception.Message, StringComparison.Ordinal);
    }

    private static LoopbackSite ApiSite(string prefix) =>
        WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                var api = app.MapApi(prefix);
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
