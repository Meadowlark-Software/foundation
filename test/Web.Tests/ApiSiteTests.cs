using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.Testing;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class ApiSiteTests : IAsyncLifetime
{
    private const string Me = "/api/me";
    private const string Welcome = "/api/welcome";
    private const string AdaKey = "4f1c2a9e";
    private const string AdaName = "Ada";
    private const string NameOutsideAscii = "Zoë Ångström";

    private readonly ApiSite _site = new(new ApiSiteOptions { Map = MapPersonEndpoints });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task AnEndpointUnderTheApiPrefixSeesTheSignedInPersonsKeyAndName() =>
        Assert.Equal($"{AdaKey}|{AdaName}", await _site.ClientSignedInAs(AdaKey, AdaName).GetStringAsync(Me, Token));

    [Fact]
    public async Task APersonGivenOnlyAKeyOrOnlyANameHasOnlyThatClaim()
    {
        Assert.Equal($"{AdaKey}|", await _site.ClientSignedInAs(key: AdaKey).GetStringAsync(Me, Token));
        Assert.Equal($"|{AdaName}", await _site.ClientSignedInAs(name: AdaName).GetStringAsync(Me, Token));
    }

    [Fact]
    public async Task ANameOutsideAsciiArrivesAsWritten() =>
        Assert.Equal($"|{NameOutsideAscii}", await _site.ClientSignedInAs(name: NameOutsideAscii).GetStringAsync(Me, Token));

    [Fact]
    public async Task NoOneSignedInIsAnsweredUnauthorizedAsAProblemUnlessTheEndpointAllowsAnonymous()
    {
        using var refused = await _site.Client.GetAsync(Me, Token);
        using var welcomed = await _site.Client.GetAsync(Welcome, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, welcomed.StatusCode);
    }

    [Fact]
    public void APersonWithNeitherAKeyNorANameIsRefused() =>
        Assert.Throws<ArgumentException>(() => _site.ClientSignedInAs());

    [Fact]
    public async Task AnApiAnswerCarriesTheSecurityHeadersAndCacheControlOfTheWebDefaultsForTheApi()
    {
        using var response = await _site.ClientSignedInAs(AdaKey, AdaName).GetAsync(Me, Token);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(SecurityHeaders.ApiPolicy, response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("private, no-store", response.Headers.NonValidated["Cache-Control"].ToString());
    }

    [Fact]
    public async Task AChangeFromAnotherSiteIsRefusedWhileOneWithoutSecFetchSiteGoesThrough()
    {
        var ada = _site.ClientSignedInAs(AdaKey, AdaName);
        using var crossSite = new HttpRequestMessage(HttpMethod.Post, Me);
        crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");

        using var refused = await ada.SendAsync(crossSite, Token);
        using var passed = await ada.PostAsync(Me, content: null, Token);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, passed.StatusCode);
    }

    [Fact]
    public async Task TheRateLimitsFromTheSettingsCountEachPersonApart()
    {
        await using var site = new ApiSite(new ApiSiteOptions
        {
            Settings = new Dictionary<string, string?> { ["RateLimits:PermitsPerMinute"] = "1" },
            Map = MapPersonEndpoints,
        });
        await site.StartAsync(Token);
        var ada = site.ClientSignedInAs(AdaKey, AdaName);

        using var first = await ada.GetAsync(Me, Token);
        using var second = await ada.GetAsync(Me, Token);
        using var someoneElse = await site.ClientSignedInAs(name: NameOutsideAscii).GetAsync(Me, Token);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(HttpStatusCode.OK, someoneElse.StatusCode);
    }

    [Fact]
    public async Task TheEndpointsAreMappedUnderTheGivenPrefix()
    {
        await using var site = new ApiSite(new ApiSiteOptions { Prefix = "v2", Map = MapPersonEndpoints });
        await site.StartAsync(Token);

        Assert.Equal($"{AdaKey}|", await site.ClientSignedInAs(key: AdaKey).GetStringAsync("/v2/me", Token));
    }

    [Fact]
    public async Task APersonCarriesTheClaimsTheyAreGivenAsWritten()
    {
        await using var site = new ApiSite(new ApiSiteOptions
        {
            Map = api => api.MapGet("order-id", (ClaimsPrincipal user) => user.FindFirstValue("orders:id")),
        });
        await site.StartAsync(Token);

        var ada = site.ClientSignedInWithClaims([new Claim("orders:id", "7, or=8")], key: AdaKey);

        Assert.Equal("7, or=8", await ada.GetStringAsync("/api/order-id", Token));
    }

    [Fact]
    public async Task TheWebDefaultsAndThePipelineAreChangedAsTheServiceChangesThem()
    {
        await using var site = new ApiSite(new ApiSiteOptions
        {
            Web = web => web with { ServiceUnavailableExceptions = [typeof(TimeoutException)] },
            Pipeline = pipeline => pipeline with { CompressApi = true },
            Map = api =>
            {
                api.MapGet("slow", string () => throw new TimeoutException("The source did not answer."));
                api.MapGet("list", () => TypedResults.Ok(Enumerable.Repeat("an item that compresses well", 100)));
            },
        });
        await site.StartAsync(Token);
        var ada = site.ClientSignedInAs(key: AdaKey);
        using var compressed = new HttpRequestMessage(HttpMethod.Get, "/api/list");
        compressed.Headers.Add("Accept-Encoding", "br");

        using var slow = await ada.GetAsync("/api/slow", Token);
        using var list = await ada.SendAsync(compressed, Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, slow.StatusCode);
        Assert.Equal("br", Assert.Single(list.Content.Headers.ContentEncoding));
    }

    [Fact]
    public async Task ThePeopleSignedOutEverywhereAreRecorded()
    {
        await using var site = new ApiSite(new ApiSiteOptions
        {
            Map = api => api.MapPost("sign-out-everywhere", async (ClaimsPrincipal user, IPersonSignOuts signOuts, CancellationToken token) =>
            {
                await signOuts.SignOutEverywhereAsync(user.FindFirstValue(ClaimTypes.NameIdentifier)!, token);
                return TypedResults.NoContent();
            }),
        });
        await site.StartAsync(Token);

        using var answer = await site.ClientSignedInAs(key: AdaKey).PostAsync("/api/sign-out-everywhere", content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
        Assert.Equal([AdaKey], site.SignedOutEverywhere);
    }

    private static void MapPersonEndpoints(IEndpointRouteBuilder api)
    {
        api.MapGet("me", Describe);
        api.MapPost("me", Describe);
        api.MapGet("welcome", () => "welcome").AllowAnonymous();
    }

    private static string Describe(ClaimsPrincipal user) =>
        $"{user.FindFirstValue(ClaimTypes.NameIdentifier)}|{user.FindFirstValue(ClaimTypes.Name)}";
}
