using System.Net;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class PipelineOrderTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheStepsInTheReadmesOrderStart()
    {
        await using var site = SignInSite(app =>
        {
            app.UseTransportSecurity();
            app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy);
            app.UseProblemAnswers();
            app.UseCrossSiteProtection();
            app.UseClientFiles();
            app.UseRouting();
            app.UseAuthentication();
            app.UseRateLimits();
            app.UseAuthorization();
            app.MapSession("api/session");
            app.MapClientPages("api");
        });

        await site.StartAsync(Token);
        using var response = await site.Client.GetAsync("/api/session", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RateLimitsWithoutSignInNeedNoExplicitRouting()
    {
        await using var site = WebSite.Create(app =>
        {
            app.UseRateLimits();
            app.MapGet("/api/things", () => TypedResults.NoContent());
        });

        await site.StartAsync(Token);
        using var response = await site.Client.GetAsync("/api/things", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public Task RateLimitsAfterAuthorizationAreRefused() =>
        AssertRefusedAsync(
            () => SignInSite(app =>
            {
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.UseRateLimits();
            }),
            "UseRateLimits goes before UseAuthorization");

    [Fact]
    public Task RateLimitsBeforeAuthenticationAreRefused() =>
        AssertRefusedAsync(
            () => SignInSite(app =>
            {
                app.UseRouting();
                app.UseRateLimits();
                app.UseAuthentication();
                app.UseAuthorization();
            }),
            "UseRateLimits goes after UseAuthentication");

    [Fact]
    public Task RateLimitsBeforeRoutingAreRefused() =>
        AssertRefusedAsync(
            () => WebSite.Create(app =>
            {
                app.UseRateLimits();
                app.UseRouting();
                app.MapGet("/api/things", () => TypedResults.NoContent());
            }),
            "UseRateLimits goes after UseRouting");

    [Fact]
    public Task ClientFilesAfterRoutingAreRefused() =>
        AssertRefusedAsync(
            () => WebSite.Create(app =>
            {
                app.UseRouting();
                app.UseClientFiles();
                app.MapClientPages("api");
            }),
            "UseClientFiles goes before UseRouting");

    [Fact]
    public Task ClientFilesWithoutExplicitRoutingAreRefused() =>
        AssertRefusedAsync(
            () => WebSite.Create(app =>
            {
                app.UseClientFiles();
                app.MapClientPages("api");
            }),
            "UseClientFiles needs an explicit UseRouting after it");

    [Fact]
    public Task AStepWithoutTheWebDefaultsSaysWhatIsMissing() =>
        AssertRefusedAsync(
            () => new LoopbackSite(new LoopbackSiteOptions { Pipeline = app => app.UseProblemAnswers() }),
            "UseProblemAnswers needs the services builder.AddWebDefaults() registers");

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public Task TheWebDefaultsWithoutAStepAreRefused(string environment) =>
        AssertRefusedAsync(
            () => WebSite.Create(app => app.MapGet("/api/things", () => TypedResults.NoContent()), environment),
            "AddWebDefaults was called but none of its steps were");

    [Fact]
    public async Task AnyOneStepStarts()
    {
        Action<WebApplication>[] steps =
        [
            app => app.UseTransportSecurity(),
            app => app.UseSecurityHeaders(SecurityHeaders.SameOriginPolicy),
            app => app.UseApiCompression("api"),
            app => app.UseProblemAnswers(),
            app => app.UseCrossSiteProtection(),
            app => app.Map("/branch", branch => branch.UseCrossSiteProtection()),
        ];
        foreach (var step in steps)
        {
            await using var site = WebSite.Create(step);

            Assert.Null(await Record.ExceptionAsync(() => site.StartAsync(Token)));
        }
    }

    [Fact]
    public Task TheSessionEndpointsWithoutSignInSayWhatIsMissing() =>
        AssertRefusedAsync(
            () => WebSite.Create(app => app.MapSession("api/session")),
            "MapSession needs the sign-in builder.AddCookieSignIn() registers");

    private static LoopbackSite SignInSite(Action<WebApplication> pipeline) =>
        WebSite.Create(pipeline, register: builder => builder.AddCookieSignIn());

    // Refused as the step is added, which creating the site does, or as the app is built.
    private static async Task AssertRefusedAsync(Func<LoopbackSite> create, string message)
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var site = create();
            await site.StartAsync(Token);
        });
        Assert.StartsWith(message, refused.Message, StringComparison.Ordinal);
    }
}
