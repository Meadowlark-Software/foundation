using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

public sealed class DevelopmentSignInTests
{
    private const string DevelopmentSignIn = "/api/session/development";

    // An address from the documentation range, as a proxy on this machine would forward it.
    private const string OtherMachine = "203.0.113.7";
    private const string Provider = "https://id.example";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task InDevelopmentWithNoProviderANameSignsInAPersonWhoseKeyIsMadeFromIt()
    {
        await using var site = await StartAsync("Development", authority: null);

        using var signIn = await PostNameAsync(site, " Ada ");
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        var answered = await signIn.Content.ReadFromJsonAsync<SignInEndpoints.SignedIn>(Token);
        Assert.Equal("Ada", answered?.Name);

        // The roles come with the sign-in's own answer, as the request that signs in carries no session yet.
        Assert.Equal(["admin"], answered?.Roles);
        var cookie = Assert.Single(signIn.Headers.GetValues("Set-Cookie"), set => set.StartsWith("__Host-session=", StringComparison.Ordinal)).Split(';')[0];

        using var who = new HttpRequestMessage(HttpMethod.Get, "/api/who");
        who.Headers.Add("Cookie", cookie);
        using var answer = await site.Client.SendAsync(who, Token);
        Assert.Equal("development:Ada", await answer.Content.ReadFromJsonAsync<string>(Token));
    }

    [Fact]
    public async Task InDevelopmentWithNoProviderTheClientCanAskWhetherItMaySignInByNameAndAWarningIsLogged()
    {
        await using var site = await StartAsync("Development", authority: null);

        using var asked = await site.Client.GetAsync(DevelopmentSignIn, Token);

        Assert.Equal(HttpStatusCode.NoContent, asked.StatusCode);
        Assert.Contains(site.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning && logged.Message.Contains("Anyone may sign in as anyone", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.NotFound, (await site.Client.GetAsync("/api/session/sign-in", Token)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ANameIsRequired(string name)
    {
        await using var site = await StartAsync("Development", authority: null);

        using var signIn = await PostNameAsync(site, name);

        Assert.Equal(HttpStatusCode.BadRequest, signIn.StatusCode);
        Assert.Contains("required", await signIn.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANameTooLongIsRefused()
    {
        await using var site = await StartAsync("Development", authority: null);

        using var signIn = await PostNameAsync(site, new string('a', 101));

        Assert.Contains("tooLong", await signIn.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Production", Provider)]
    [InlineData("Staging", Provider)]
    [InlineData("Development", Provider)]
    public async Task TheDevelopmentSignInIsAbsentWithAProviderOrOutsideDevelopment(string environment, string authority)
    {
        await using var site = await StartAsync(environment, authority);

        using var signIn = await PostNameAsync(site, "Ada");
        using var asked = await site.Client.GetAsync(DevelopmentSignIn, Token);

        Assert.Equal(HttpStatusCode.NotFound, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, asked.StatusCode);
        Assert.DoesNotContain(site.Logs.GetSnapshot(), logged => logged.Message.Contains("Anyone may sign in", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void OutsideDevelopmentWithNoProviderTheHostRefusesToStartNamingTheSettings(string environment)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => Site(environment, authority: null));

        Assert.Contains("SignIn:OpenId:Authority is not set", refused.Message, StringComparison.Ordinal);
        Assert.Contains("SignIn:OpenId:ClientId", refused.Message, StringComparison.Ordinal);
    }

    // A host started as Development by mistake, where others can reach it, must not let them sign in as anyone.
    [Fact]
    public async Task TheDevelopmentSignInIsAbsentToAnotherMachine()
    {
        await using var site = await StartAsync("Development", authority: null);

        using var asked = new HttpRequestMessage(HttpMethod.Get, DevelopmentSignIn);
        asked.Headers.Add("X-Forwarded-For", OtherMachine);
        using var askedAnswer = await site.Client.SendAsync(asked, Token);
        using var signIn = new HttpRequestMessage(HttpMethod.Post, DevelopmentSignIn) { Content = JsonContent.Create(new { name = "Ada" }) };
        signIn.Headers.Add("Sec-Fetch-Site", "same-origin");
        signIn.Headers.Add("X-Forwarded-For", OtherMachine);
        using var signInAnswer = await site.Client.SendAsync(signIn, Token);

        Assert.Equal(HttpStatusCode.NotFound, askedAnswer.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, signInAnswer.StatusCode);
        Assert.False(signInAnswer.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task WhenThePersonsRolesCannotBeFoundOutTheSignInIs503AndSetsNoSession()
    {
        await using var site = await StartAsync("Development", authority: null);

        using var signIn = await PostNameAsync(site, AdaIsAdmin.Unknowable);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, signIn.StatusCode);
        Assert.Equal("application/problem+json", signIn.Content.Headers.ContentType?.MediaType);
        Assert.False(signIn.Headers.Contains("Set-Cookie"));
    }

    private static LoopbackSite Site(string environment, string? authority) =>
        WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                var api = app.MapApi("api");
                api.MapGet("who", (ClaimsPrincipal person) => TypedResults.Ok(person.FindFirstValue(ClaimTypes.NameIdentifier)));
            },
            environment,
            new Dictionary<string, string?> { ["SignIn:OpenId:Authority"] = authority, ["SignIn:OpenId:ClientId"] = "orders-client" },
            register: builder =>
            {
                builder.AddOpenIdSignIn();
                builder.AddPersonRoles<AdaIsAdmin>();
            });

    private static async Task<LoopbackSite> StartAsync(string environment, string? authority)
    {
        var site = Site(environment, authority);
        await site.StartAsync(Token);
        return site;
    }

    private static async Task<HttpResponseMessage> PostNameAsync(LoopbackSite site, string name)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, DevelopmentSignIn) { Content = JsonContent.Create(new { name }) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        return await site.Client.SendAsync(request, Token);
    }

    /// <summary>Gives the person signed in as Ada in development the admin role.</summary>
    internal sealed class AdaIsAdmin : IPersonRoles
    {
        /// <summary>The name of a person whose roles cannot be found out.</summary>
        public const string Unknowable = "Unknowable";

        public ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string person, CancellationToken cancellationToken) =>
            person == SignInEndpoints.DevelopmentKeyPrefix + Unknowable
                ? throw new PersonRolesUnavailableException("The roles of this person are never known.")
                : ValueTask.FromResult<IReadOnlyCollection<string>>(person == "development:Ada" ? ["admin"] : []);
    }
}
