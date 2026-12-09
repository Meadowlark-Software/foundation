using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Web.Testing;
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

    private static void MapPersonEndpoints(IEndpointRouteBuilder api)
    {
        api.MapGet("me", Describe);
        api.MapPost("me", Describe);
        api.MapGet("welcome", () => "welcome").AllowAnonymous();
    }

    private static string Describe(ClaimsPrincipal user) =>
        $"{user.FindFirstValue(ClaimTypes.NameIdentifier)}|{user.FindFirstValue(ClaimTypes.Name)}";
}
