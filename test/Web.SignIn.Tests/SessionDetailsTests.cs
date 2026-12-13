using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

public sealed class SessionDetailsTests
{
    private const string Session = "/api/session";
    private const string DevelopmentSignIn = "/api/session/development";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheSessionAndASignInByNameAnswerTheAppsDetailsBesideTheNameAndRoles()
    {
        await using var site = await StartAsync(withDetails: true);

        using var signIn = await PostNameAsync(site, "Ada");
        var signedIn = JsonElement.Parse(await signIn.Content.ReadAsStringAsync(Token));
        using var session = await GetSessionAsync(site, CookieOf(signIn));
        var known = JsonElement.Parse(await session.Content.ReadAsStringAsync(Token));

        foreach (var answer in new[] { signedIn, known })
        {
            Assert.Equal("Ada", answer.GetProperty("name").GetString());
            Assert.Equal("development:Ada", answer.GetProperty("details").GetProperty("personId").GetString());
            Assert.Equal(["Ada's alt"], answer.GetProperty("details").GetProperty("characters").EnumerateArray().Select(item => item.GetString()));
        }
    }

    [Fact]
    public async Task WithoutDetailsTheAnswersLeaveThemOut()
    {
        await using var site = await StartAsync(withDetails: false);

        using var signIn = await PostNameAsync(site, "Ada");
        using var session = await GetSessionAsync(site, CookieOf(signIn));

        Assert.False(JsonElement.Parse(await signIn.Content.ReadAsStringAsync(Token)).TryGetProperty("details", out _));
        Assert.False(JsonElement.Parse(await session.Content.ReadAsStringAsync(Token)).TryGetProperty("details", out _));
    }

    [Fact]
    public async Task DetailsThatCannotBeToldAnswerTheSession503()
    {
        await using var site = await StartAsync(withDetails: true);
        using var signIn = await PostNameAsync(site, "Ada");
        PersonDetails.Down = true;

        try
        {
            using var session = await GetSessionAsync(site, CookieOf(signIn));

            Assert.Equal(HttpStatusCode.ServiceUnavailable, session.StatusCode);
        }
        finally
        {
            PersonDetails.Down = false;
        }
    }

    [Fact]
    public void SecondDetailsAreRefused()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.AddSessionDetails<PersonDetails>();

        Assert.Throws<InvalidOperationException>(() => builder.AddSessionDetails<PersonDetails>());
    }

    private static string CookieOf(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"), set => set.StartsWith("__Host-session=", StringComparison.Ordinal)).Split(';')[0];

    private static async Task<LoopbackSite> StartAsync(bool withDetails)
    {
        var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                app.MapApi();
            },
            "Development",
            new Dictionary<string, string?> { ["SignIn:OpenId:ClientId"] = "orders-client" },
            register: builder =>
            {
                builder.AddOpenIdSignIn();
                if (withDetails)
                {
                    builder.AddSessionDetails<PersonDetails>();
                }
            });
        await site.StartAsync(Token);
        return site;
    }

    private static async Task<HttpResponseMessage> PostNameAsync(LoopbackSite site, string name)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, DevelopmentSignIn) { Content = JsonContent.Create(new { name }) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        return await site.Client.SendAsync(request, Token);
    }

    private static async Task<HttpResponseMessage> GetSessionAsync(LoopbackSite site, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Session);
        request.Headers.Add("Cookie", cookie);
        return await site.Client.SendAsync(request, Token);
    }

    internal sealed record Details(string? PersonId, IReadOnlyList<string> Characters);

    internal sealed class PersonDetails : ISessionDetails
    {
        public static bool Down { get; set; }

        public ValueTask<object?> DetailsOfAsync(ClaimsPrincipal person, CancellationToken cancellationToken) =>
            Down
                ? throw new ServiceUnavailableException("The characters could not be read.")
                : ValueTask.FromResult<object?>(new Details(person.FindFirstValue(ClaimTypes.NameIdentifier), [$"{person.Identity?.Name}'s alt"]));
    }
}
