using System.Net;
using System.Net.Http.Json;
using Meadowlark.Foundation.Actors.Testing;
using Meadowlark.Foundation.Web.SignIn.Tests;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Actors.Groceries.Tests;

/// <summary>Who gets in, over HTTP, as the app runs on the internet.</summary>
public sealed class SiteTests : IAsyncDisposable
{
    private const string Subject = "248289761001";

    private readonly ActorTest _actors = new(TimeProvider.System);
    private readonly List<IAsyncDisposable> _started = [];

    public SiteTests()
    {
        _actors.Serve(GroceryMessage.Kind, _ => new GroceryList());
        _actors.Serve(WeekMessage.Kind, _ => new Week());
        _actors.Serve(CookbookMessage.Kind, _ => new Cookbook());
        _actors.Serve(HabitsMessage.Kind, _ => new Habits());
        _actors.Serve(SafeMessage.Kind, _ => new Safe());
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var each in Enumerable.Reverse(_started))
        {
            await each.DisposeAsync();
        }

        await _actors.DisposeAsync();
    }

    [Theory]
    [InlineData("ada@example.com", true)]
    [InlineData(Subject, true)]
    [InlineData("bob@example.com", false)]
    [InlineData(null, false)]
    public async Task OnlyThoseOnTheListGetInAndNobodyWithoutOne(string? listed, bool isIn)
    {
        var site = await SiteAsync(listed, await ProviderAsync());

        var browser = await SignInAsync(site);

        Assert.Equal(isIn ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/session", Cancellation)).StatusCode);
        Assert.Equal(isIn ? HttpStatusCode.NoContent : HttpStatusCode.Unauthorized, (await AddAsync(browser, "milk")).StatusCode);
        Assert.Equal(isIn ? 1 : 0, (await ListAsync()).Count);
    }

    [Theory]
    [InlineData("GET", "live/2026-12-21")]
    [InlineData("GET", "habits")]
    [InlineData("PUT", "list/finish")]
    [InlineData("DELETE", "weeks/2026-12-21/Monday")]
    [InlineData("DELETE", "meals/0b7a8a5e-3a53-4d5a-9f5e-0a1b2c3d4e5f")]
    public async Task NothingIsToldOrDoneForOneWhoIsNotSignedIn(string method, string path)
    {
        var site = await SiteAsync("ada@example.com", await ProviderAsync());

        using var answer = await site.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), $"/api/{path}"), Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, answer.StatusCode);
    }

    [Fact]
    public async Task WhatAPersonAddsIsInTheirNameWhateverTheRequestSays()
    {
        var provider = await ProviderAsync();
        var browser = await SignInAsync(await SiteAsync("ada@example.com", provider));

        using var added = await browser.PostAsJsonAsync("/api/list/add", new { text = "2 lb beef", by = "Bob" }, Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, added.StatusCode);
        Assert.Equal("Ada", Assert.Single(Assert.Single(await ListAsync()).Reasons).For);
    }

    [Fact]
    public async Task ASessionOutlastsTheBrowserAndTheAppButNotTheListNorSigningOut()
    {
        var provider = await ProviderAsync();
        var first = await SiteAsync("ada@example.com", provider);
        var cookie = await CookieOfAsync(first);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
        await first.DisposeAsync();

        var second = await SiteAsync("ada@example.com", provider);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(second, HttpMethod.Get, cookie));

        var without = await SiteAsync("bob@example.com", provider);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(without, HttpMethod.Get, cookie));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(second, HttpMethod.Get, cookie));

        // As from a lost phone, whose cookie someone has a copy of.
        Assert.Equal(HttpStatusCode.NoContent, await StatusAsync(second, HttpMethod.Delete, cookie));
        var third = await SiteAsync("ada@example.com", provider);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(third, HttpMethod.Get, cookie));
    }

    [Fact]
    public async Task TheAppDoesNotStartOnTheInternetWithNobodyOnTheListOrNoProvider()
    {
        var provider = await ProviderAsync();

        foreach (var nobody in (string?[])[null, string.Empty])
        {
            Assert.Contains("AllowedPeople must be", (await Assert.ThrowsAnyAsync<Exception>(() => SiteAsync(nobody, provider, "Production"))).ToString(), StringComparison.Ordinal);
        }

        Assert.Contains("Authority", (await Assert.ThrowsAnyAsync<Exception>(() => SiteAsync("ada@example.com", null, "Production"))).ToString(), StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient browser, string text) => browser.PostAsJsonAsync("/api/list/add", new { text }, Cancellation);

    private static async Task<HttpStatusCode> StatusAsync(LoopbackSite site, HttpMethod method, string cookie)
    {
        using var request = new HttpRequestMessage(method, "/api/session");
        request.Headers.Add("Cookie", cookie.Split(';')[0]);
        using var answer = await site.Client.SendAsync(request, Cancellation);
        return answer.StatusCode;
    }

    private static async Task<HttpClient> SignInAsync(LoopbackSite site)
    {
        var browser = site.ClientKeepingCookies();
        using var callback = await CallbackAsync(browser);
        return browser;
    }

    private static async Task<string> CookieOfAsync(LoopbackSite site)
    {
        using var callback = await CallbackAsync(site.ClientKeepingCookies());
        return Assert.Single(callback.Headers.GetValues("Set-Cookie"), each => each.StartsWith("__Host-session=", StringComparison.Ordinal));
    }

    private static async Task<HttpResponseMessage> CallbackAsync(HttpClient browser)
    {
        using var toProvider = await browser.GetAsync("/api/session/sign-in?returnUrl=/", Cancellation);
        using var atProvider = await browser.GetAsync(toProvider.Headers.Location, Cancellation);
        return await browser.GetAsync(atProvider.Headers.Location, Cancellation);
    }

    private async Task<IReadOnlyList<Item>> ListAsync() =>
        (await _actors.Get(GroceryMessage.Kind, HouseholdId.Home).GetGroceriesAsync(Cancellation)).Require().Items;

    private async Task<FakeOpenIdProvider> ProviderAsync()
    {
        var provider = new FakeOpenIdProvider("groceries", "not-a-real-secret", Subject, "Ada Lovelace", TimeProvider.System)
        {
            MoreClaims = { ["given_name"] = "Ada", ["email"] = "ada@example.com", ["email_verified"] = true },
        };
        _started.Add(provider);
        await provider.StartAsync(Cancellation);
        return provider;
    }

    private async Task<LoopbackSite> SiteAsync(string? listed, FakeOpenIdProvider? provider, string environment = "Development")
    {
        // The provider here has no HTTPS, which only development puts up with.
        var issuer = provider?.Issuer();
        var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Environment = environment,
            Settings = new Dictionary<string, string?>
            {
                // A list is a key for each entry, and one with none is an empty value.
                [listed is "" ? "SignIn:OpenId:AllowedPeople" : "SignIn:OpenId:AllowedPeople:0"] = listed,
                ["SignIn:OpenId:Authority"] = environment == "Production" ? issuer?.Replace("http:", "https:", StringComparison.Ordinal) : issuer,
                ["SignIn:OpenId:ClientId"] = "groceries",
                ["SignIn:OpenId:ClientSecret"] = "not-a-real-secret",
            },
            Register = builder =>
            {
                builder.Services.AddSingleton<IActors>(_actors);
                builder.Services.AddSingleton(TimeProvider.System);
                builder.AddGroceries();
            },
            Pipeline = app => app.UseGroceries(),
        });
        _started.Add(site);
        await site.StartAsync(Cancellation);
        return site;
    }
}
