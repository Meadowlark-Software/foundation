using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Net.Http.Headers;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class PersistentSessionTests : IAsyncLifetime
{
    private const string SignIn = "/api/test-sign-in";
    private const string Orders = "/api/orders";

    private static readonly TimeSpan IdleTimeout = TimeSpan.FromDays(30);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
    private readonly LoopbackSite _site;

    public PersistentSessionTests() =>
        _site = WebSite.Create(
            app =>
            {
                app.UseProblemAnswers();
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.MapPost(SignIn, context => context.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "ada")], "Test")))).AllowAnonymous();
                app.MapGet(Orders, () => TypedResults.Ok(Array.Empty<string>()));
            },
            settings: new Dictionary<string, string?>
            {
                ["SignIn:IsPersistent"] = "true",
                ["SignIn:IdleTimeout"] = "30.00:00:00",
                ["SignIn:MaxAge"] = "90.00:00:00",
            },
            register: builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(_time);
                builder.AddCookieSignIn();
            });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task TheBrowserKeepsTheCookieForTheIdleTimeoutAndLongerOnceUseRenewsTheSession()
    {
        using var signedIn = await _site.Client.PostAsync(SignIn, null, Token);
        var first = SessionCookieOf(signedIn);
        Assert.Equal(_time.GetUtcNow() + IdleTimeout, first.Expires);

        _time.Advance(TimeSpan.FromDays(20));
        using var request = new HttpRequestMessage(HttpMethod.Get, Orders);
        request.Headers.Add("Cookie", $"{first.Name}={first.Value}");
        using var renewed = await _site.Client.SendAsync(request, Token);

        Assert.Equal(_time.GetUtcNow() + IdleTimeout, SessionCookieOf(renewed).Expires);
    }

    private static SetCookieHeaderValue SessionCookieOf(HttpResponseMessage response) =>
        SetCookieHeaderValue.Parse(response.Headers.GetValues("Set-Cookie").Single());
}
