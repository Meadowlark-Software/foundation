using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SessionSignInControllerTests : IAsyncLifetime
{
    private const int SignInPermitsPerMinute = 3;

    private readonly LoopbackSite _site = WebSite.Create(
        app =>
        {
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
            app.MapApi("api");
            app.MapControllers();
        },
        settings: new Dictionary<string, string?> { ["RateLimits:SignInPermitsPerMinute"] = $"{SignInPermitsPerMinute}" },
        register: builder =>
        {
            builder.AddCookieSignIn();
            builder.Services.AddControllers().AddApplicationPart(typeof(SessionSignInControllerTests).Assembly);
        });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task AControllersSignInAnswersUnderTheSessionToSomeoneWithoutOneAndSignsThemIn()
    {
        using var signIn = await _site.Client.PostAsync("/api/session/name-sign-in/ada", content: null, Token);
        var cookie = signIn.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/session");
        request.Headers.Add("Cookie", cookie);
        using var session = await _site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);
        Assert.Equal("ada", (await session.Content.ReadFromJsonAsync<SessionEndpointExtensions.SessionAnswer>(Token))?.Name);
    }

    [Fact]
    public async Task AControllersRouteOfItsOwnGoesUnderTheSession()
    {
        using var provider = await _site.Client.GetAsync("/api/session/name/provider", Token);

        Assert.Equal(HttpStatusCode.OK, provider.StatusCode);
        Assert.Equal("names", await provider.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task AControllersSignInIsLimitedAsTheSessionsSignInsAre()
    {
        for (var attempt = 0; attempt < SignInPermitsPerMinute; attempt++)
        {
            using var admitted = await _site.Client.PostAsync("/api/session/name-sign-in/bob", content: null, Token);
            Assert.Equal(HttpStatusCode.NoContent, admitted.StatusCode);
        }

        using var refused = await _site.Client.PostAsync("/api/session/name-sign-in/bob", content: null, Token);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    [Fact]
    public async Task TheControllersRoutesAreNotAnsweredOutsideTheSession()
    {
        using var outside = await _site.Client.PostAsync("/name-sign-in/ada", content: null, Token);

        Assert.NotEqual(HttpStatusCode.NoContent, outside.StatusCode);
        Assert.False(outside.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public void ASignInWithNoSessionPathIsRefused() =>
        Assert.Throws<ArgumentException>(() => new SessionSignInAttribute("/"));
}

/// <summary>A sign-in by name, as a service that keeps to controllers would write its provider's.</summary>
[ApiController]
[SessionSignIn("api/session")]
public sealed class NameSignInController : ControllerBase
{
    [HttpPost("name-sign-in/{name}")]
    public async Task<IActionResult> SignInAsync(string name)
    {
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], CookieAuthenticationDefaults.AuthenticationScheme)));
        return NoContent();
    }
}

/// <summary>A sign-in whose controller has a route of its own, which goes under the session's.</summary>
[ApiController]
[SessionSignIn("api/session")]
[Route("name")]
public sealed class NameProviderController : ControllerBase
{
    [HttpGet("provider")]
    public IActionResult Provider() => Content("names");
}
