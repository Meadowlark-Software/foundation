using System.Net;
using System.Text.Json;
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
    private const string Costly = "/api/rankings";
    private const string Slow = "/api/slow";
    private const string ClientFile = "/styles.css";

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

    [Fact]
    public async Task ARefusalSaysWhenToTryAgainInItsBodyToo()
    {
        await using var site = await StartAsync(permitsPerMinute: 1);

        using var allowed = await site.Client.GetAsync(Things, Token);
        using var refused = await site.Client.GetAsync(Things, Token);
        var problem = JsonElement.Parse(await refused.Content.ReadAsStringAsync(Token));

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Equal(429, problem.GetProperty("status").GetInt32());
        Assert.Equal(refused.Headers.RetryAfter?.Delta?.TotalSeconds, problem.GetProperty(Problems.RetryAfterSecondsMember).GetInt32());
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task CostlyEndpointsHaveTheirOwnLimitForEachPerson()
    {
        await using var site = await StartAsync(permitsPerMinute: 100, more: new Dictionary<string, string?> { ["RateLimits:CostlyPermitsPerMinute"] = "2" });

        var ada = await SendAsync(site, HttpMethod.Post, Costly, "ada", times: 3);
        var grace = await SendAsync(site, HttpMethod.Post, Costly, "grace", times: 2);
        var adaReads = await SendAsync(site, HttpMethod.Get, Things, "ada", times: 3);

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.TooManyRequests], ada);
        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent], grace);
        Assert.All(adaReads, status => Assert.Equal(HttpStatusCode.NoContent, status));
    }

    [Fact]
    public async Task APersonWithTooManyRequestsUnderWayIsRefusedWithoutATime()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var site = await StartAsync(
            permitsPerMinute: 100,
            more: new Dictionary<string, string?> { ["RateLimits:RequestsAtOnce"] = "1", ["RateLimits:RequestsWaiting"] = "0" },
            slowStarted: started,
            slowUntil: release.Task);

        var underWay = SendAsync(site, HttpMethod.Get, Slow, "ada", times: 1);
        await started.Task.WaitAsync(Token);
        var refused = await RefusedAsync(site, "ada");
        var grace = await SendAsync(site, HttpMethod.Get, Things, "grace", times: 1);
        release.SetResult();

        Assert.Equal([HttpStatusCode.NoContent], await underWay);
        Assert.False(JsonElement.Parse(refused).TryGetProperty(Problems.RetryAfterSecondsMember, out _));
        Assert.Equal([HttpStatusCode.NoContent], grace);
    }

    [Fact]
    public async Task TheClientsFilesHaveALimitOfTheirOwnForEachAddress()
    {
        await using var site = await StartAsync(permitsPerMinute: 100, more: new Dictionary<string, string?> { ["RateLimits:FilePermitsPerMinute"] = "2" });

        var files = await SendAsync(site, HttpMethod.Get, ClientFile, person: null, times: 3);
        var reads = await SendAsync(site, HttpMethod.Get, Things, person: null, times: 3);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], files);
        Assert.All(reads, status => Assert.Equal(HttpStatusCode.NoContent, status));
    }

    [Fact]
    public async Task AddressesInOneIpv6NetworkShareALimit()
    {
        await using var site = await StartAsync(permitsPerMinute: 100, signInPermitsPerMinute: 2, readProxies: true);

        var sameNetwork = new List<HttpStatusCode>();
        foreach (var address in (string[])["2001:db8:1:2::1", "2001:db8:1:2::2", "2001:db8:1:2:ffff::3"])
        {
            sameNetwork.Add(await SignInFromAsync(site, address));
        }

        var otherNetwork = await SignInFromAsync(site, "2001:db8:1:3::1");

        Assert.Equal([HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.TooManyRequests], sameNetwork);
        Assert.Equal(HttpStatusCode.NoContent, otherNetwork);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    public void AnAddressIsCountedByItsNetwork(string address, string key)
    {
        Assert.Equal(key, RateLimitSettings.AddressKey(IPAddress.Parse(address)));
    }

    [Theory]
    [InlineData("PermitsPerMinute", "0", "must be at least 1")]
    [InlineData("SignInPermitsPerMinute", "0", "must be at least 1")]
    [InlineData("CostlyPermitsPerMinute", "0", "must be at least 1")]
    [InlineData("FilePermitsPerMinute", "0", "must be at least 1")]
    [InlineData("RequestsAtOnce", "0", "must be at least 1")]
    [InlineData("RequestsWaiting", "-1", "must be at least 0")]
    public void ALimitOutOfRangeStopsTheStart(string setting, string value, string message)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [$"RateLimits:{setting}"] = value });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddWebDefaults());

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    private static async Task<LoopbackSite> StartAsync(
        int permitsPerMinute,
        int signInPermitsPerMinute = 10,
        bool readProxies = false,
        IReadOnlyDictionary<string, string?>? more = null,
        TaskCompletionSource? slowStarted = null,
        Task? slowUntil = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["RateLimits:PermitsPerMinute"] = permitsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RateLimits:SignInPermitsPerMinute"] = signInPermitsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        foreach (var (key, value) in more ?? new Dictionary<string, string?>())
        {
            settings[key] = value;
        }

        var site = WebSite.Create(
            app =>
            {
                // The test's requests come from the machine itself, which is always a listed proxy, so they can name an address.
                if (readProxies)
                {
                    app.UseTransportSecurity();
                }

                app.UseProblemAnswers();
                app.UseClientFiles();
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
                app.MapPost(Costly, () => TypedResults.NoContent()).RequireRateLimiting(RateLimits.Costly);
                app.MapGet(Slow, async () =>
                {
                    slowStarted?.TrySetResult();
                    await (slowUntil ?? Task.CompletedTask);
                    return TypedResults.NoContent();
                });
            },
            settings: settings);
        await site.StartAsync(Token);
        return site;
    }

    private static async Task<HttpStatusCode> SignInFromAsync(LoopbackSite site, string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SignIn);
        request.Headers.Add("X-Forwarded-For", address);
        using var response = await site.Client.SendAsync(request, Token);
        return response.StatusCode;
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

    /// <summary>
    /// Asks once the slow request holds the person's one place, and returns the refusal's body. Asking before it did, a
    /// request could take the place for a moment and have the slow one refused instead.
    /// </summary>
    private static async Task<string> RefusedAsync(LoopbackSite site, string person)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Things);
        request.Headers.Add(PersonHeader, person);
        using var response = await site.Client.SendAsync(request, Token);
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        return await response.Content.ReadAsStringAsync(Token);
    }
}
