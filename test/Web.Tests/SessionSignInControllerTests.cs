using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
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

    private IEnumerable<RouteEndpoint> ControllerEndpoints() =>
        _site.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null);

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
    public void EveryRouteOfASignInsControllerIsUnderTheSessionUnlessItIsAbsolute()
    {
        var routes = ControllerEndpoints()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.GetCustomAttributes(typeof(SessionSignInAttribute), inherit: false).Length > 0)
            .Select(endpoint => endpoint.RoutePattern.RawText)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.Equal(
            ["api/session/code-sign-in", "api/session/guarded", "api/session/name-sign-in/{name}", "api/session/name/provider", "elsewhere"],
            routes);
    }

    [Fact]
    public async Task AnActionThatAsksForAuthorizationIsNotOpenedToAnyoneNorGivenTheSignInsLimit()
    {
        using var guarded = await _site.Client.GetAsync("/api/session/guarded", Token);
        var endpoint = Assert.Single(ControllerEndpoints(), endpoint => endpoint.RoutePattern.RawText == "api/session/guarded");

        Assert.Equal(HttpStatusCode.Unauthorized, guarded.StatusCode);
        Assert.Null(endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>());
    }

    [Fact]
    public async Task AnActionWhoseRouteIsAbsoluteIsNotUnderTheSessionNorOpenedToAnyone()
    {
        using var elsewhere = await _site.Client.GetAsync("/elsewhere", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, elsewhere.StatusCode);
    }

    [Fact]
    public void ASignInsActionsAreLeftOutOfTheOpenApiDocumentAndOtherControllersAreNot()
    {
        var described = _site.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>().ApiDescriptionGroups.Items
            .SelectMany(group => group.Items)
            .Where(description => description.ActionDescriptor is ControllerActionDescriptor)
            .Select(description => description.RelativePath)
            .ToList();

        Assert.Contains("api/visible", described);
        Assert.DoesNotContain(described, path => path?.StartsWith("api/session/name", StringComparison.Ordinal) is true);
        Assert.DoesNotContain("api/session/guarded", described);
    }

    [Fact]
    public async Task ADocumentedSignInsActionsAreInTheOpenApiDocumentAndStillOpenToAnyone()
    {
        var described = _site.Services.GetRequiredService<IApiDescriptionGroupCollectionProvider>().ApiDescriptionGroups.Items
            .SelectMany(group => group.Items)
            .Select(description => description.RelativePath)
            .ToList();
        using var signIn = await _site.Client.PostAsync("/api/session/code-sign-in", content: null, Token);

        Assert.Contains("api/session/code-sign-in", described);
        Assert.Equal(HttpStatusCode.NoContent, signIn.StatusCode);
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

    [Authorize]
    [HttpGet("guarded")]
    public IActionResult Guarded() => NoContent();

    [HttpGet("/elsewhere")]
    public IActionResult Elsewhere() => NoContent();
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

/// <summary>A sign-in the client calls through the document's types, as one that posts back a provider's code does.</summary>
[ApiController]
[SessionSignIn("api/session", Documented = true)]
public sealed class CodeSignInController : ControllerBase
{
    [HttpPost("code-sign-in")]
    public IActionResult SignIn() => NoContent();
}

/// <summary>A controller of the API's own, which the OpenAPI document describes.</summary>
[ApiController]
[Route("api/visible")]
public sealed class VisibleController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => NoContent();
}
