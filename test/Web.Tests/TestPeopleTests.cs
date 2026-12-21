using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class TestPeopleTests
{
    private const string Key = "5";
    private const string Name = "Åsa";
    private const string Admin = "admin";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void APrincipalIsSignedInWithTheKeyNameAndRolesAsFoundationsSignInGivesThem()
    {
        var person = TestPeople.SignedIn(key: Key, name: Name, roles: [Admin], claims: [new Claim("tenant", "north")]);

        Assert.True(person.Identity?.IsAuthenticated);
        Assert.Equal(Key, person.PersonKey());
        Assert.Equal(Name, person.Identity?.Name);
        Assert.True(person.IsInRole(Admin));
        Assert.Equal("north", person.FindFirstValue("tenant"));
    }

    [Fact]
    public void APrincipalNamedOnlyByNameHasThatNameAsItsKey() =>
        Assert.Equal(Name, TestPeople.SignedIn(name: Name).PersonKey());

    [Fact]
    public void APrincipalWithNeitherKeyNorNameIsRefused() =>
        Assert.Throws<ArgumentException>(() => TestPeople.SignedIn(roles: [Admin]));

    [Fact]
    public async Task ASiteWithTheTestSignInGivesAClientTheServicesOwnSession()
    {
        await using var site = CookieSite(testSignIn: true);
        await site.StartAsync(Token);

        var client = await site.ClientSignedInAsAsync(key: Key, name: Name, roles: [Admin], cancellationToken: Token);
        using var mine = await client.GetAsync("/api/mine", Token);
        using var session = await client.GetAsync("/api/session", Token);

        Assert.Equal(Key, await mine.Content.ReadAsStringAsync(Token));
        var answer = await session.Content.ReadFromJsonAsync<SessionEndpointExtensions.SessionAnswer>(Token);
        Assert.Equal(Name, answer?.Name);
        Assert.Equal([Admin], answer?.Roles);
        Assert.Equal(HttpStatusCode.Unauthorized, (await site.Client.GetAsync("/api/mine", Token)).StatusCode);
    }

    [Fact]
    public async Task ASiteWithoutTheTestSignInMapsNoneAndSaysHowToAskForIt()
    {
        await using var site = CookieSite(testSignIn: false);
        await site.StartAsync(Token);

        using var posted = await site.Client.PostAsync(LoopbackSite.TestSignInPath, content: null, Token);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => site.ClientSignedInAsAsync(key: Key, cancellationToken: Token));

        Assert.NotEqual(HttpStatusCode.NoContent, posted.StatusCode);
        Assert.Contains(nameof(LoopbackSiteOptions.TestSignIn), thrown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATestSignInNamingNoOneIsRefused()
    {
        await using var site = CookieSite(testSignIn: true);
        await site.StartAsync(Token);

        using var posted = await site.Client.PostAsync(LoopbackSite.TestSignInPath, content: null, Token);

        Assert.Equal(HttpStatusCode.BadRequest, posted.StatusCode);
    }

    private static LoopbackSite CookieSite(bool testSignIn) =>
        new(new LoopbackSiteOptions
        {
            TestSignIn = testSignIn,
            Register = builder =>
            {
                builder.AddWebDefaults();
                builder.AddCookieSignIn();
            },
            Pipeline = app =>
            {
                app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
                app.MapApi().MapGet("mine", (HttpContext context) => context.User.RequiredPersonKey());
            },
        });
}
