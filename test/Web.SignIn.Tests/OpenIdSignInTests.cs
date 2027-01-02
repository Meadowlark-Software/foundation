using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

public sealed class OpenIdSignInTests : IAsyncLifetime
{
    private const string ClientId = "orders-client";
    private const string FakeClientSecret = "not-a-real-secret";
    private const string Subject = "248289761001";
    private const string PersonName = "Ada Lovelace";
    private const string PlantSession = "/api/test-plant-session";
    private const string Place = "/orders/17?tab=lines";
    private const int PermitsPerMinute = 10;

    private readonly FakeOpenIdProvider _provider = new(ClientId, FakeClientSecret, Subject, PersonName, TimeProvider.System);

    // Follows no redirects and keeps no cookies, so that the test checks each step of the flow and sends the cookies itself.
    private readonly HttpClient _browser = new(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false });
    private LoopbackSite? _site;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private LoopbackSite Site => _site ?? throw new InvalidOperationException("The site starts in InitializeAsync.");

    public async ValueTask InitializeAsync()
    {
        await _provider.StartAsync(Token);
        _site = OrdersSite(_provider.Issuer());
        await _site.StartAsync(Token);
    }

    public async ValueTask DisposeAsync()
    {
        _browser.Dispose();
        if (_site is not null)
        {
            await _site.DisposeAsync();
        }

        await _provider.DisposeAsync();
    }

    [Fact]
    public async Task SigningInThroughTheProviderGivesASessionTheNextSameSiteRequestCarries()
    {
        // The client's page sends the browser to the sign-in endpoint, a same-origin navigation.
        using var signIn = await SendAsync(HttpMethod.Get, Site.Address, $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(Place)}", "same-origin");
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        var toProvider = signIn.Headers.Location ?? throw new InvalidOperationException("The sign-in response has no Location header.");
        var flowCookies = SetCookies(signIn);

        // The correlation and nonce cookies must come back with the provider's cross-site navigation, so they are SameSite=None.
        Assert.Equal(2, flowCookies.Count);
        Assert.All(flowCookies, cookie => Assert.Contains("samesite=none", cookie, StringComparison.OrdinalIgnoreCase));
        Assert.All(flowCookies, cookie => Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase));

        // The provider signs the person in and sends the browser back, a cross-site navigation by GET.
        using var atProvider = await _browser.GetAsync(toProvider, Token);
        Assert.Equal("code", _provider.LastAuthorizationQuery["response_type"]);
        Assert.False(_provider.LastAuthorizationQuery.ContainsKey("response_mode"), "The request sets response_mode, but query is the code flow's default.");
        Assert.Equal("S256", _provider.LastAuthorizationQuery["code_challenge_method"]);
        Assert.Equal(new Uri(Site.Address, "/signin-oidc").ToString(), _provider.LastAuthorizationQuery["redirect_uri"]);
        var back = atProvider.Headers.Location ?? throw new InvalidOperationException("The provider's response has no Location header.");

        // The cross-site guard allows the callback because it is a GET. The browser does not send the Strict session cookie with it.
        using var callback = await SendAsync(HttpMethod.Get, Site.Address, back.PathAndQuery, "cross-site", Pairs(flowCookies));
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal(Place, callback.Headers.Location?.OriginalString);
        var session = Assert.Single(SetCookies(callback), cookie => cookie.StartsWith("__Host-session=", StringComparison.Ordinal));
        Assert.Contains("samesite=strict", session, StringComparison.OrdinalIgnoreCase);

        // The redirect leads to a page, which needs no session, so it works without the Strict cookie.
        using var page = await SendAsync(HttpMethod.Get, Site.Address, Place, "cross-site");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        // The page's own requests are same-origin, so the browser sends the Strict cookie, and they are signed in.
        var cookie = Pairs([session]);
        using var who = await SendAsync(HttpMethod.Get, Site.Address, "/api/who", "same-origin", cookie);
        Assert.Equal(HttpStatusCode.OK, who.StatusCode);
        Assert.Equal(Subject, await who.Content.ReadFromJsonAsync<string>(Token));
        using var answer = await SendAsync(HttpMethod.Get, Site.Address, "/api/session", "same-origin", cookie);
        var signedIn = await answer.Content.ReadFromJsonAsync<SignInEndpoints.SignedIn>(Token);
        Assert.Equal(PersonName, signedIn?.Name);

        // The roles the provider's RoleClaim gives, each once, in order.
        Assert.Equal(["admin", "reader"], signedIn?.Roles);
    }

    // The cookie handler would otherwise reuse the request's session, and its key, for the new person, so a copy of the old
    // cookie would hold their session. The browser sends the Strict cookie with the callback if the provider is on the same site.
    [Fact]
    public async Task SigningInOverASessionTheBrowserHeldEndsItAndGivesANewKey()
    {
        var sessions = new MemoryTicketStore();
        await using var site = OrdersSite(_provider.Issuer(), sessions: sessions);
        await site.StartAsync(Token);
        using var planting = await SendAsync(HttpMethod.Get, site.Address, PlantSession, "same-origin");
        var planted = Pairs(SetCookies(planting));
        Assert.Equal(HttpStatusCode.OK, await StatusOfWhoAsync(site, planted));

        using var signIn = await SendAsync(HttpMethod.Get, site.Address, "/api/session/sign-in", "same-origin", planted);
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        using var callback = await SendAsync(
            HttpMethod.Get, site.Address, atProvider.Headers.Location?.PathAndQuery ?? "/", "same-site", $"{Pairs(SetCookies(signIn))}; {planted}");

        // A browser keeps the last cookie set with a given name.
        var session = Pairs([SetCookies(callback).Last(cookie => cookie.StartsWith("__Host-session=", StringComparison.Ordinal))]);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfWhoAsync(site, planted));
        using var who = await SendAsync(HttpMethod.Get, site.Address, "/api/who", "same-origin", session);
        Assert.Equal(Subject, await who.Content.ReadFromJsonAsync<string>(Token));
        Assert.Equal(1, sessions.Count);
    }

    [Fact]
    public async Task AnApiCallWithoutASessionIsStillAnswered401NotSentToTheProvider()
    {
        using var response = await SendAsync(HttpMethod.Get, Site.Address, "/api/orders", "same-origin");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task AnAnswerPostedFromTheProvidersSiteIsRefusedByTheCrossSiteGuard()
    {
        using var response = await SendAsync(HttpMethod.Post, Site.Address, "/signin-oidc", "cross-site");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("/%09/evil.example/")]
    public async Task ASignInThatWouldReturnToAnotherSiteIsRefused(string returnUrl)
    {
        using var response = await SendAsync(HttpMethod.Get, Site.Address, $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(Uri.UnescapeDataString(returnUrl))}", "same-origin");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("notOwnPlace", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Empty(_provider.LastAuthorizationQuery);
    }

    [Fact]
    public async Task ASignInWithNoPlaceReturnsToTheSitesRoot()
    {
        using var signIn = await SendAsync(HttpMethod.Get, Site.Address, "/api/session/sign-in", "same-origin");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        using var callback = await SendAsync(HttpMethod.Get, Site.Address, atProvider.Headers.Location?.PathAndQuery ?? "/", "cross-site", Pairs(SetCookies(signIn)));

        Assert.Equal("/", callback.Headers.Location?.OriginalString);
        Assert.DoesNotContain(SetCookies(callback), cookie => cookie.StartsWith("sign-in-failed=", StringComparison.Ordinal));
    }

    // The package replaces the event, so it must call the service's handler, after reducing the claims to those a session keeps.
    [Fact]
    public async Task AServicesOwnTokenValidatedHandlerRunsAndSeesThePersonsKey()
    {
        string? seen = null;
        await using var site = OrdersSite(_provider.Issuer(), configureOpenId: options => options.Events.OnTokenValidated = context =>
        {
            seen = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return Task.CompletedTask;
        });
        await site.StartAsync(Token);

        using var signIn = await SendAsync(HttpMethod.Get, site.Address, "/api/session/sign-in", "same-origin");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        using var callback = await SendAsync(HttpMethod.Get, site.Address, atProvider.Headers.Location?.PathAndQuery ?? "/", "cross-site", Pairs(SetCookies(signIn)));

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal(Subject, seen);
    }

    [Fact]
    public async Task ACallbackWithoutItsCorrelationCookieSendsThePersonBackSignedOut()
    {
        using var signIn = await SendAsync(HttpMethod.Get, Site.Address, $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(Place)}", "same-origin");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);

        using var callback = await SendAsync(HttpMethod.Get, Site.Address, atProvider.Headers.Location?.PathAndQuery ?? "/", "cross-site");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.DoesNotContain(SetCookies(callback), cookie => cookie.StartsWith("__Host-session=", StringComparison.Ordinal));

        // The client's script reads the marker, so it is not HttpOnly, and it lapses if no client does.
        var marker = Assert.Single(SetCookies(callback), cookie => cookie.StartsWith("sign-in-failed=1;", StringComparison.Ordinal));
        Assert.DoesNotContain("httponly", marker, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=60", marker, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", marker, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Site.Logs.GetSnapshot(), logged => logged.Message.Contains("sent back signed out", StringComparison.Ordinal));
    }

    // One sign-in could be returned from forever: each return called the provider, which may then refuse the site, and wrote to the log.
    [Theory]
    [InlineData("/signin-oidc?code=junk&state=", PermitsPerMinute)]
    [InlineData("/signin-oidc?id_token=junk&state=", 0)]
    public async Task ReturningFromTheProviderOverAndOverIsLimitedBeforeTheProviderOrTheLogHearsOfIt(string callback, int tokenRequests)
    {
        using var signIn = await SendAsync(HttpMethod.Get, Site.Address, "/api/session/sign-in", "same-origin");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        var path = callback + Uri.EscapeDataString(_provider.LastAuthorizationQuery["state"]);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < PermitsPerMinute + 5; i++)
        {
            using var response = await SendAsync(HttpMethod.Get, Site.Address, path, "cross-site", Pairs(SetCookies(signIn)));
            statuses.Add(response.StatusCode);
            Assert.Equal(response.StatusCode == HttpStatusCode.TooManyRequests, response.Headers.RetryAfter is not null);
        }

        Assert.Equal(PermitsPerMinute, statuses.Count(status => status == HttpStatusCode.Redirect));
        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
        Assert.Equal(tokenRequests, _provider.TokenRequests);
        Assert.Equal(PermitsPerMinute, Site.Logs.GetSnapshot().Count(logged => logged.Message.Contains("sent back signed out", StringComparison.Ordinal)));
    }

    // The browser showed the person the 429's JSON in place of the app.
    [Fact]
    public async Task APersonOverTheLimitComesBackToTheirPlaceWithTheFailureMarked()
    {
        var start = $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(Place)}";
        using var signIn = await SendAsync(HttpMethod.Get, Site.Address, start, "same-origin");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        var callback = $"/signin-oidc?code=junk&state={Uri.EscapeDataString(_provider.LastAuthorizationQuery["state"])}";
        for (var i = 0; i < PermitsPerMinute; i++)
        {
            using var counted = await SendAsync(HttpMethod.Get, Site.Address, start, "same-origin");
            using var returned = await SendAsync(HttpMethod.Get, Site.Address, callback, "cross-site", Pairs(SetCookies(signIn)));
        }

        using var startedAgain = await SendAsync(HttpMethod.Get, Site.Address, start, "same-origin", navigates: true);
        using var startedForAnotherSite = await SendAsync(
            HttpMethod.Get, Site.Address, "/api/session/sign-in?returnUrl=https%3A%2F%2Fevil.example", "same-origin", navigates: true);
        using var returnedAgain = await SendAsync(HttpMethod.Get, Site.Address, callback, "cross-site", Pairs(SetCookies(signIn)), navigates: true);
        using var called = await SendAsync(HttpMethod.Get, Site.Address, start, "same-origin");

        AssertSentBack(startedAgain, Place);
        AssertSentBack(startedForAnotherSite, "/");
        AssertSentBack(returnedAgain, Place);
        Assert.Equal(HttpStatusCode.TooManyRequests, called.StatusCode);
    }

    // The browser showed the person the 500's JSON in place of the app.
    [Fact]
    public async Task APersonWhoseProviderCannotBeReachedComesBackToTheirPlaceWithTheFailureMarked()
    {
        await _provider.DisposeAsync();

        using var signIn = await SendAsync(
            HttpMethod.Get, Site.Address, $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(Place)}", "same-origin", navigates: true);

        AssertSentBack(signIn, Place);
        Assert.Contains(Site.Logs.GetSnapshot(), logged => logged.Message.Contains("sent back signed out", StringComparison.Ordinal));
    }

    // What a provider sends when the person cancels, or it refuses them.
    [Fact]
    public async Task APersonWhoCancelsAtTheProviderComesBackToTheirPlaceWithTheFailureMarked()
    {
        using var signIn = await SendAsync(HttpMethod.Get, Site.Address, $"/api/session/sign-in?returnUrl={Uri.EscapeDataString(Place)}", "same-origin");
        using var atProvider = await _browser.GetAsync(signIn.Headers.Location, Token);
        var state = _provider.LastAuthorizationQuery["state"];

        using var callback = await SendAsync(
            HttpMethod.Get, Site.Address, $"/signin-oidc?error=access_denied&state={Uri.EscapeDataString(state)}", "cross-site", Pairs(SetCookies(signIn)));

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal(Place, callback.Headers.Location?.OriginalString);
        Assert.Contains(SetCookies(callback), cookie => cookie.StartsWith("sign-in-failed=1;", StringComparison.Ordinal));
        Assert.DoesNotContain(SetCookies(callback), cookie => cookie.StartsWith("__Host-session=", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("ResponseMode")]
    [InlineData("ResponseType")]
    [InlineData("UsePkce")]
    [InlineData("SignInScheme")]
    [InlineData("TokenValidationParameters.ValidateAudience")]
    public async Task AServiceCannotWeakenTheEssentialsOfSigningIn(string option)
    {
        await using var site = OrdersSite("https://id.example", configureOpenId: options =>
        {
            switch (option)
            {
                case "ResponseMode":
                    options.ResponseMode = "form_post";
                    break;
                case "ResponseType":
                    options.ResponseType = "id_token";
                    break;
                case "UsePkce":
                    options.UsePkce = false;
                    break;
                case "SignInScheme":
                    options.SignInScheme = "External";
                    break;
                default:
                    options.TokenValidationParameters.ValidateAudience = false;
                    break;
            }
        });

        var refused = await Assert.ThrowsAsync<OptionsValidationException>(() => site.StartAsync(Token));

        Assert.Contains($"{option} is", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OutsideDevelopmentTheProvidersMetadataMustComeOverHttps()
    {
        await using var site = OrdersSite("https://id.example", "Production", options => options.RequireHttpsMetadata = false);

        var refused = await Assert.ThrowsAsync<OptionsValidationException>(() => site.StartAsync(Token));

        Assert.Contains("RequireHttpsMetadata is 'False'", refused.Message, StringComparison.Ordinal);
    }

    private static void AssertSentBack(HttpResponseMessage response, string place)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(place, response.Headers.Location?.OriginalString);
        Assert.Contains(SetCookies(response), cookie => cookie.StartsWith("sign-in-failed=1;", StringComparison.Ordinal));
    }

    private static List<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) ? [.. cookies] : [];

    private static string Pairs(IEnumerable<string> setCookies) => string.Join("; ", setCookies.Select(cookie => cookie.Split(';')[0]));

    private static LoopbackSite OrdersSite(string authority, string environment = "Development", Action<OpenIdConnectOptions>? configureOpenId = null, ITicketStore? sessions = null) =>
        WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                var api = app.MapApi();
                api.MapGet("orders", () => TypedResults.Ok(Array.Empty<string>()));
                api.MapGet("who", (ClaimsPrincipal person) => TypedResults.Ok(person.FindFirstValue(ClaimTypes.NameIdentifier)));
                app.MapGet(PlantSession, context => context.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "someone-else")], "Test")))).AllowAnonymous();
            },
            environment,
            new Dictionary<string, string?>
            {
                ["SignIn:OpenId:Authority"] = authority,
                ["SignIn:OpenId:ClientId"] = ClientId,
                ["SignIn:OpenId:ClientSecret"] = FakeClientSecret,
                ["SignIn:OpenId:RoleClaim"] = "roles",
            },
            register: builder =>
            {
                builder.AddOpenIdSignIn(openId => openId, configureOpenId);
                if (sessions is not null)
                {
                    builder.Services.Configure<CookieAuthenticationOptions>(
                        CookieAuthenticationDefaults.AuthenticationScheme, options => options.SessionStore = sessions);
                }
            });

    private async Task<HttpStatusCode> StatusOfWhoAsync(LoopbackSite site, string cookie)
    {
        using var response = await SendAsync(HttpMethod.Get, site.Address, "/api/who", "same-origin", cookie);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri site, string pathAndQuery, string fetchSite, string? cookie = null, bool navigates = false)
    {
        using var request = new HttpRequestMessage(method, new Uri(site, pathAndQuery));
        request.Headers.Add("Sec-Fetch-Site", fetchSite);
        if (navigates)
        {
            request.Headers.Add("Sec-Fetch-Mode", "navigate");
        }

        if (!string.IsNullOrEmpty(cookie))
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await _browser.SendAsync(request, Token);
    }
}
