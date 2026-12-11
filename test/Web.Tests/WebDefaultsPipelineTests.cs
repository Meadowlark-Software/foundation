using System.Net;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class WebDefaultsPipelineTests
{
    private const string ProblemType = "application/problem+json";
    private const string Things = "/api/things";
    private const string SignIn = "/api/sign-in";
    private const string ClientFile = "/styles.css";
    private const string FramesOnlyItself = "default-src 'self'; frame-ancestors 'self'";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ACrossSiteChangeIsRefusedWithTheSecurityHeadersAndAProblem()
    {
        await using var site = await StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, Things);
        request.Headers.Add("Sec-Fetch-Site", "cross-site");

        using var response = await site.Client.SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ProblemType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(SecurityHeaders.SameOriginPolicy, response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task AnApiRouteThatDoesNotExistIsA404Problem()
    {
        await using var site = await StartAsync();

        using var response = await site.Client.GetAsync("/api/missing", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ProblemType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task TheClientsFilesAreServedAndAnyOtherPathIsAPage()
    {
        await using var site = await StartAsync();

        using var file = await site.Client.GetAsync(ClientFile, Token);
        using var page = await site.Client.GetAsync("/privacy", Token);

        Assert.Equal("text/css", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task WithSignInAnEndpointNeedsASession()
    {
        await using var site = await StartAsync(signIn: true);

        using var response = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WithoutSignInItStartsAndAnswers()
    {
        await using var site = await StartAsync(signIn: false);

        using var response = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnEndpointsOwnRateLimitApplies(bool signIn)
    {
        await using var site = await StartAsync(signIn, new Dictionary<string, string?> { ["RateLimits:SignInPermitsPerMinute"] = "1" });

        using var allowed = await site.Client.PostAsync(SignIn, null, Token);
        using var refused = await site.Client.PostAsync(SignIn, null, Token);

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(ProblemType, refused.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ARequestPastTheLimitIsRefusedBeforeSignInRefusesIt()
    {
        await using var site = await StartAsync(signIn: true, new Dictionary<string, string?> { ["RateLimits:PermitsPerMinute"] = "1" });

        using var unauthorized = await site.Client.GetAsync(Things, Token);
        using var refused = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    [Fact]
    public async Task AnEndpointKeepsASecurityHeaderItSetsItselfAndGetsTheRest()
    {
        await using var site = WebSite.Create(app =>
        {
            app.UseWebDefaults(new WebPipeline { ServesClientFiles = false, ApiPrefix = "api" });
            app.MapGet(Things, (HttpContext context) =>
            {
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                return TypedResults.NoContent();
            });
        });
        await site.StartAsync(Token);

        using var response = await site.Client.GetAsync(Things, Token);

        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal(SecurityHeaders.ApiPolicy, response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task AServiceCanGiveItsOwnPolicyAndServeNoFiles()
    {
        await using var site = WebSite.Create(app =>
        {
            app.UseWebDefaults(new WebPipeline { ContentSecurityPolicy = FramesOnlyItself, ServesClientFiles = false });
            app.MapGet(Things, () => TypedResults.NoContent());
        });
        await site.StartAsync(Token);

        using var file = await site.Client.GetAsync(ClientFile, Token);

        Assert.Equal(HttpStatusCode.NotFound, file.StatusCode);
        Assert.Equal(FramesOnlyItself, file.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task WithoutTheWebDefaultsItSaysWhatIsMissing()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var site = new LoopbackSite(new LoopbackSiteOptions { Pipeline = app => app.UseWebDefaults() });
            await site.StartAsync(Token);
        });

        Assert.StartsWith("UseWebDefaults needs the services builder.AddWebDefaults() registers", refused.Message, StringComparison.Ordinal);
    }

    private static async Task<LoopbackSite> StartAsync(bool signIn = true, IReadOnlyDictionary<string, string?>? settings = null)
    {
        var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                app.MapGet(Things, () => TypedResults.NoContent());
                app.MapPost(Things, () => TypedResults.NoContent());
                app.MapPost(SignIn, () => TypedResults.NoContent()).AllowAnonymous().RequireRateLimiting(RateLimits.SignIn);
                app.MapClientPages("api");
            },
            settings: settings,
            register: builder =>
            {
                if (signIn)
                {
                    builder.AddCookieSignIn();
                }
            });
        await site.StartAsync(Token);
        return site;
    }
}
