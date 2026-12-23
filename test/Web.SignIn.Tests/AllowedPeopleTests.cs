using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

public sealed class AllowedPeopleTests : IAsyncLifetime
{
    private const string ClientId = "groceries-client";
    private const string FakeClientSecret = "not-a-real-secret";
    private const string Subject = "248289761001";
    private const string SomeoneElsesSubject = "248289761002";
    private const string Email = "ada@example.com";
    private const string SomeoneElsesEmail = "grace@example.com";
    private const string Place = "/orders";

    private readonly FakeOpenIdProvider _provider = new(ClientId, FakeClientSecret, Subject, "Ada Lovelace", TimeProvider.System);
    private readonly HttpClient _browser = new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false });

    // Shared by every site of a test, as a mounted volume shares them between one run of an app and the next.
    private readonly IDataProtectionProvider _keys = new EphemeralDataProtectionProvider();
    private readonly List<LoopbackSite> _sites = [];

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _provider.StartAsync(Token);

    public async ValueTask DisposeAsync()
    {
        _browser.Dispose();
        foreach (var site in _sites)
        {
            await site.DisposeAsync();
        }

        await _provider.DisposeAsync();
    }

    [Theory]
    [InlineData(Subject)]
    [InlineData(Email)]
    [InlineData("Ada@Example.com")]
    public async Task APersonListedByTheirSubOrVerifiedEmailSignsInAndStaysSignedIn(string listed)
    {
        SendEmail(isVerified: true);
        var site = await StartAsync(SomeoneElsesEmail, listed);

        var session = await SignInAsync(site);

        Assert.NotNull(session);
        Assert.Equal(HttpStatusCode.OK, await StatusOfWhoAsync(site, session));
    }

    // Some providers send the claim as text.
    [Fact]
    public async Task AVerifiedClaimSentAsTextCounts()
    {
        SendEmail(isVerified: "true");
        var site = await StartAsync(Email);

        Assert.NotNull(await SignInAsync(site));
    }

    [Theory]
    [InlineData(false)]
    [InlineData("no")]
    [InlineData(null)]
    public async Task AnEmailAddressTheProviderDoesNotSayIsVerifiedLetsNoOneIn(object? isVerified)
    {
        SendEmail(isVerified);
        var site = await StartAsync(Email);

        Assert.Null(await SignInAsync(site));
    }

    // A provider may let a person choose their own sub, which must not pass for an address nobody verified.
    [Fact]
    public void ASubThatLooksLikeAListedEmailAddressLetsNoOneIn()
    {
        var settings = new OpenIdSignInSettings { AllowedPeople = [Email] };

        Assert.False(settings.Allows(subject: Email, verifiedEmail: null));
    }

    [Fact]
    public async Task SomeoneNotListedComesBackSignedOutAndTheLogGivesTheirSubButNotTheirAddress()
    {
        SendEmail(isVerified: true);
        var serviceHandlerRan = false;
        var site = await StartAsync([SomeoneElsesEmail, SomeoneElsesSubject], tokenValidated: () => serviceHandlerRan = true);

        Assert.Null(await SignInAsync(site));

        Assert.False(serviceHandlerRan);
        var logs = site.Logs.GetSnapshot();
        Assert.Contains(logs, logged => logged.Message.Contains($"Refused the sign-in of the person whose sub is '{Subject}'", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, logged => logged.Message.Contains(Email, StringComparison.OrdinalIgnoreCase));
    }

    // The browser used to go to "/", because failing the sign-in in an event drops the properties that hold the place.
    [Fact]
    public async Task SomeoneNotListedComesBackToTheirPlaceWithTheFailureMarked()
    {
        var site = await StartAsync(SomeoneElsesSubject);

        using var callback = await CallBackAsync(site, Place);

        AssertSentBackSignedOut(callback);
    }

    [Fact]
    public async Task SomeoneTheServicesOwnHandlerRefusesComesBackToTheirPlaceWithTheFailureMarked()
    {
        var site = await StartAsync([], register: builder => builder.Services.Configure<OpenIdConnectOptions>(
            OpenIdConnectDefaults.AuthenticationScheme,
            options => options.Events.OnTokenValidated = context =>
            {
                context.Fail("The service refused the person.");
                return Task.CompletedTask;
            }));

        using var callback = await CallBackAsync(site, Place);

        AssertSentBackSignedOut(callback);
    }

    [Theory]
    [InlineData(Subject)]
    [InlineData(Email)]
    public async Task APersonTakenOffTheListLosesTheirSessionWhenTheAppRestartsAndOneStillOnItDoesNot(string listed)
    {
        SendEmail(isVerified: true);
        var session = await SignInAsync(await StartAsync(listed, SomeoneElsesEmail)) ?? throw new InvalidOperationException("The sign-in gave no session.");

        var stillListed = await StartAsync(listed);
        var takenOff = await StartAsync(SomeoneElsesEmail);

        Assert.Equal(HttpStatusCode.OK, await StatusOfWhoAsync(stillListed, session));
        using var refused = await SendAsync(takenOff, "/api/who", session);
        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", Assert.Single(SetCookies(refused)), StringComparison.Ordinal);
        var logs = takenOff.Logs.GetSnapshot();
        Assert.Contains(logs, logged => logged.Message.Contains($"Ended a session of the person whose sub is '{Subject}'", StringComparison.Ordinal));
        Assert.DoesNotContain(logs, logged => logged.Message.Contains(Email, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ASessionFromBeforeThereWasAListEndsUnlessItsSubIsListed()
    {
        SendEmail(isVerified: true);
        var session = await SignInAsync(await StartAsync([])) ?? throw new InvalidOperationException("The sign-in gave no session.");

        Assert.Equal(HttpStatusCode.OK, await StatusOfWhoAsync(await StartAsync(Subject), session));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfWhoAsync(await StartAsync(Email), session));
    }

    // The service's cookie events are set after the list's, and must run beside it, not in its place.
    [Fact]
    public async Task AServicesOwnCookieEventsDoNotReplaceTheCheck()
    {
        SendEmail(isVerified: true);
        var validated = 0;
        void CountValidations(WebApplicationBuilder builder) => builder.Services.Configure<CookieAuthenticationOptions>(
            CookieAuthenticationDefaults.AuthenticationScheme,
            options => options.Events.OnValidatePrincipal = _ =>
            {
                validated++;
                return Task.CompletedTask;
            });
        var listed = await StartAsync([Email], register: CountValidations);
        var takenOff = await StartAsync([SomeoneElsesEmail], register: CountValidations);
        var session = await SignInAsync(listed) ?? throw new InvalidOperationException("The sign-in gave no session.");

        Assert.Equal(HttpStatusCode.OK, await StatusOfWhoAsync(listed, session));
        Assert.Equal(1, validated);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfWhoAsync(takenOff, session));
        Assert.Equal(1, validated);
    }

    private static void AssertSentBackSignedOut(HttpResponseMessage callback)
    {
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal(Place, callback.Headers.Location?.OriginalString);
        Assert.Contains(SetCookies(callback), cookie => cookie.StartsWith("sign-in-failed=1;", StringComparison.Ordinal));
        Assert.Null(SessionCookieOf(callback));
    }

    private static List<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) ? [.. cookies] : [];

    private static string? SessionCookieOf(HttpResponseMessage response) =>
        SetCookies(response).SingleOrDefault(cookie => cookie.StartsWith("__Host-session=", StringComparison.Ordinal));

    private void SendEmail(object? isVerified)
    {
        _provider.MoreClaims["email"] = Email;
        if (isVerified is not null)
        {
            _provider.MoreClaims["email_verified"] = isVerified;
        }
    }

    private Task<LoopbackSite> StartAsync(params string[] people) => StartAsync(people, tokenValidated: null);

    // Starts the app with a list of people, or with none if there are none to list.
    private async Task<LoopbackSite> StartAsync(string[] people, Action? tokenValidated = null, Action<WebApplicationBuilder>? register = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["SignIn:OpenId:Authority"] = _provider.Issuer(),
            ["SignIn:OpenId:ClientId"] = ClientId,
            ["SignIn:OpenId:ClientSecret"] = FakeClientSecret,
        };
        foreach (var (index, person) in people.Index())
        {
            settings[$"SignIn:OpenId:AllowedPeople:{index}"] = person;
        }

        var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                app.MapApi().MapGet("who", (ClaimsPrincipal person) => TypedResults.Ok(person.FindFirstValue(ClaimTypes.NameIdentifier)));
            },
            "Development",
            settings,
            register: builder =>
            {
                builder.Services.AddSingleton(_keys);
                builder.AddOpenIdSignIn(openId => openId, options => options.Events.OnTokenValidated = _ =>
                {
                    tokenValidated?.Invoke();
                    return Task.CompletedTask;
                });
                register?.Invoke(builder);
            });
        _sites.Add(site);
        await site.StartAsync(Token);
        return site;
    }

    // Signs in through the provider, and returns the session's cookie, or null if there is none.
    private async Task<string?> SignInAsync(LoopbackSite site)
    {
        using var callback = await CallBackAsync(site);
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        var session = SessionCookieOf(callback);
        Assert.Equal(session is null, SetCookies(callback).Exists(cookie => cookie.StartsWith("sign-in-failed=1;", StringComparison.Ordinal)));
        return session?.Split(';')[0];
    }

    private async Task<HttpResponseMessage> CallBackAsync(LoopbackSite site, string returnUrl = "/")
    {
        using var signIn = await SendAsync(site, $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(returnUrl)}");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        return await SendAsync(
            site, atProvider.Headers.Location?.PathAndQuery ?? "/", string.Join("; ", SetCookies(signIn).Select(cookie => cookie.Split(';')[0])));
    }

    private async Task<HttpStatusCode> StatusOfWhoAsync(LoopbackSite site, string session)
    {
        using var response = await SendAsync(site, "/api/who", session);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> SendAsync(LoopbackSite site, string pathAndQuery, string? cookie = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(site.Address, pathAndQuery));
        if (!string.IsNullOrEmpty(cookie))
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await _browser.SendAsync(request, Token);
    }
}
