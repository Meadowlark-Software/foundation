using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SignInTests : IAsyncLifetime
{
    private const string Session = "/api/session";
    private const string Orders = "/api/orders";
    private const string Export = "/api/orders.csv";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
    private readonly TestSite _site;
    private HttpClient? _client;

    public SignInTests()
    {
        _site = new TestSite(
            app =>
            {
                app.UseProblemAnswers();
                app.UseClientFiles();
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.MapPost("/api/test-sign-in", SignInAsync).AllowAnonymous();
                app.MapGet(Orders, () => TypedResults.Ok(Array.Empty<string>()));
                app.MapGet(Export, (HttpContext context) => context.Response.WriteAsync("id,total"));
                app.MapGet("/api/admin", (HttpContext context) => context.Response.WriteAsync("secrets")).RequireAuthorization(policy => policy.RequireRole("admin"));
                app.MapSession("api/session");
                app.MapClientPages("api");
            },
            services: builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(_time);
                builder.AddCookieSignIn();
            });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Cookies are carried by hand: the session cookie is Secure, which a cookie container keeps from a plain loopback site.
    private HttpClient Client => _client ?? throw new InvalidOperationException("The client is made in InitializeAsync.");

    public async ValueTask InitializeAsync()
    {
        await _site.StartAsync(Token);
        _client = new HttpClient(new SocketsHttpHandler { UseCookies = false }) { BaseAddress = _site.Client.BaseAddress };
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _site.DisposeAsync();
    }

    [Fact]
    public async Task TheSessionCookieIsKeptToThisHostOverHttpsFromItsOwnPagesAndAwayFromScripts()
    {
        using var response = await Client.PostAsync("/api/test-sign-in", null, Token);

        var attributes = response.Headers.GetValues("Set-Cookie").Single().Split("; ").Skip(1).Select(attribute => attribute.ToLowerInvariant());
        Assert.Equal(["path=/", "secure", "samesite=strict", "httponly"], attributes);
        Assert.StartsWith("__Host-session=", response.Headers.GetValues("Set-Cookie").Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSessionSaysWhoIsSignedIn()
    {
        var cookie = await SignInAsync();

        using var response = await GetAsync(Session, cookie);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ada", (await response.Content.ReadFromJsonAsync<SessionEndpointExtensions.SessionAnswer>(Token))?.Name);
    }

    [Theory]
    [InlineData(Session)]
    [InlineData(Orders)]
    [InlineData(Export)]
    public async Task AnEndpointNeedsASessionUnlessItSaysOtherwiseAndIsAnswered401NotARedirect(string path)
    {
        using var response = await GetAsync(path, cookie: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task TheClientsPagesNeedNoSession()
    {
        using var response = await GetAsync("/orders/17", cookie: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ARequestThePersonMayNotMakeIsAnswered403NotARedirect()
    {
        using var response = await GetAsync("/api/admin", await SignInAsync());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ASessionLeftUnusedForAnHourEnds()
    {
        var cookie = await SignInAsync();

        _time.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));

        _time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, cookie));
    }

    [Fact]
    public async Task UsePastHalfAnHourRenewsTheSession()
    {
        var cookie = await SignInAsync();

        _time.Advance(TimeSpan.FromMinutes(40));
        using var renewing = await GetAsync(Orders, cookie);
        cookie = CookieOf(renewing) ?? throw new InvalidOperationException("Use past halfway should renew the session.");

        _time.Advance(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));
    }

    [Fact]
    public async Task ASessionEndsTwelveHoursAfterSigningInHoweverMuchItIsUsed()
    {
        var cookie = await SignInAsync();
        for (var used = TimeSpan.FromMinutes(40); used < TimeSpan.FromHours(12); used += TimeSpan.FromMinutes(40))
        {
            _time.Advance(TimeSpan.FromMinutes(40));
            using var response = await GetAsync(Orders, cookie);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            cookie = CookieOf(response) ?? cookie;
        }

        _time.Advance(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, cookie));
    }

    [Fact]
    public async Task EndingTheSessionClearsTheCookieAndEndingNoneIsNoFailure()
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, Session);
        request.Headers.Add("Cookie", await SignInAsync());
        using var signedOut = await Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", signedOut.Headers.GetValues("Set-Cookie").Single(), StringComparison.Ordinal);

        using var again = await Client.DeleteAsync(Session, Token);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
    }

    private static async Task SignInAsync(HttpContext context) =>
        await context.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ada")], CookieAuthenticationDefaults.AuthenticationScheme)));

    private static string? CookieOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies.Single().Split(';')[0] : null;

    private async Task<string> SignInAsync()
    {
        using var response = await Client.PostAsync("/api/test-sign-in", null, Token);
        return CookieOf(response) ?? throw new InvalidOperationException("Signing in set no cookie.");
    }

    private async Task<HttpStatusCode> StatusOfAsync(string path, string cookie)
    {
        using var response = await GetAsync(path, cookie);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        return await Client.SendAsync(request, Token);
    }
}
