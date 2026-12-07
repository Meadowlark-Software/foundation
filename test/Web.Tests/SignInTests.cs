using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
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
    private readonly LoopbackSite _site;

    /// <summary>Who the service's own check of each session no longer lets in.</summary>
    private readonly HashSet<string> _barred = new(StringComparer.Ordinal);

    public SignInTests()
    {
        _site = WebSite.Create(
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
            register: builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(_time);
                builder.AddCookieSignIn(options => options.Events.OnValidatePrincipal = context =>
                {
                    if (_barred.Contains(context.Principal?.Identity?.Name ?? string.Empty))
                    {
                        context.RejectPrincipal();
                    }

                    return Task.CompletedTask;
                });
            });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Cookies are carried by hand, as the site's client keeps none: the session cookie is Secure, which a cookie
    // container would keep from a plain loopback site anyway.
    private HttpClient Client => _site.Client;

    public async ValueTask InitializeAsync()
    {
        await _site.StartAsync(Token);
    }

    public ValueTask DisposeAsync() => _site.DisposeAsync();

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
    public async Task TheServicesOwnCheckOfASessionCanEndIt()
    {
        var cookie = await SignInAsync();
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));

        _barred.Add("ada");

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
