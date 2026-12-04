using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class RateLimitTests
{
    private const string PersonHeader = "X-Test-Person";
    private const string Things = "/api/things";
    private const string SignIn = "/api/sign-in";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnAddressPastItsLimitIsAnswered429WithWhenToTryAgain()
    {
        await using var site = await StartAsync(permitsPerMinute: 3);

        var statuses = await SendAsync(site, HttpMethod.Get, Things, person: null, times: 3);
        using var refused = await site.Client.GetAsync(Things, Token);

        Assert.All(statuses, status => Assert.Equal(HttpStatusCode.NoContent, status));
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        var retryAfter = refused.Headers.RetryAfter?.Delta ?? TimeSpan.Zero;
        Assert.InRange(retryAfter, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task EachSignedInPersonHasALimitOfTheirOwn()
    {
        await using var site = await StartAsync(permitsPerMinute: 2);

        var ada = await SendAsync(site, HttpMethod.Get, Things, "ada", times: 3);
        var grace = await SendAsync(site, HttpMethod.Get, Things, "grace", times: 2);

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.TooManyRequests], ada);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent], grace);
    }

    [Fact]
    public async Task EndpointsThatSignPeopleInHaveTheStricterLimit()
    {
        await using var site = await StartAsync(permitsPerMinute: 100, signInPermitsPerMinute: 2);

        var signIns = await SendAsync(site, HttpMethod.Post, SignIn, person: null, times: 3);
        var others = await SendAsync(site, HttpMethod.Get, Things, person: null, times: 3);

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.TooManyRequests], signIns);
        Assert.All(others, status => Assert.Equal(HttpStatusCode.NoContent, status));
    }

    [Theory]
    [InlineData("0", "10")]
    [InlineData("300", "0")]
    public void ALimitBelowOneStopsTheStart(string permits, string signInPermits)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimits:PermitsPerMinute"] = permits,
            ["RateLimits:SignInPermitsPerMinute"] = signInPermits,
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddWebDefaults());

        Assert.Contains("must be at least 1", exception.Message, StringComparison.Ordinal);
    }

    private static async Task<LoopbackSite> StartAsync(int permitsPerMinute, int signInPermitsPerMinute = 10)
    {
        var site = WebSite.Create(
            app =>
            {
                app.UseProblemAnswers();
                app.UseRouting();

                // Stands in for sign-in: the person a test names in a header is the signed-in user.
                app.Use((context, next) =>
                {
                    var person = context.Request.Headers[PersonHeader].ToString();
                    if (person.Length > 0)
                    {
                        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, person)], "test"));
                    }

                    return next(context);
                });
                app.UseRateLimits();
                app.MapGet(Things, () => TypedResults.NoContent());
                app.MapPost(SignIn, () => TypedResults.NoContent()).RequireRateLimiting(RateLimits.SignIn);
            },
            settings: new Dictionary<string, string?>
            {
                ["RateLimits:PermitsPerMinute"] = permitsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["RateLimits:SignInPermitsPerMinute"] = signInPermitsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
        await site.StartAsync(Token);
        return site;
    }

    private static async Task<List<HttpStatusCode>> SendAsync(LoopbackSite site, HttpMethod method, string path, string? person, int times)
    {
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < times; i++)
        {
            using var request = new HttpRequestMessage(method, path);
            if (person is not null)
            {
                request.Headers.Add(PersonHeader, person);
            }

            using var response = await site.Client.SendAsync(request, Token);
            statuses.Add(response.StatusCode);
        }

        return statuses;
    }
}
