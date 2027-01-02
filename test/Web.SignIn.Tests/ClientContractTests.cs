using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Tests.Shared;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

/// <summary>
/// Tests that the API answers as the files in <c>angular/projects/angular/contract/</c> say, which the specs of
/// <c>@meadowlark-software/angular</c> answer its requests with.
/// </summary>
/// <remarks>
/// A file that differs is written again, and its test fails once. The change then shows in review, and the client's spec
/// fails if the client does not read the new answer.
/// </remarks>
public sealed class ClientContractTests
{
    private const string Session = "/api/session";
    private const string DevelopmentSignIn = "/api/session/development";

    // Nothing listens on port 1, so the provider cannot be reached.
    private const string UnreachableProvider = "https://127.0.0.1:1";

    private static readonly string Folder = Path.Combine(RepositoryFiles.RepositoryRoot, "angular", "projects", "angular", "contract");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheSessionIsAnsweredAsTheClientReadsIt()
    {
        await using var site = await StartAsync();
        using var client = site.ClientKeepingCookies();

        var signedOut = await SendAsync(client, HttpMethod.Get, Session);
        var offered = await SendAsync(client, HttpMethod.Get, DevelopmentSignIn);
        var refused = await SendAsync(client, HttpMethod.Post, DevelopmentSignIn, new { name = "" });
        var signIn = await SendAsync(client, HttpMethod.Post, DevelopmentSignIn, new { name = "Ada" });
        var session = await SendAsync(client, HttpMethod.Get, Session);
        var signOut = await SendAsync(client, HttpMethod.Delete, Session);

        // The client reads both answers with the same code.
        Assert.True(JsonNode.DeepEquals(signIn["body"], session["body"]));
        await AssertRecordedAsync(
            ("session-signed-out", signedOut),
            ("development-sign-in-offered", offered),
            ("development-sign-in-refused", refused),
            ("development-sign-in", signIn),
            ("session", session),
            ("sign-out", signOut));
    }

    [Fact]
    public async Task AFailedSignInThroughTheProviderIsMarkedAsTheClientReadsIt()
    {
        await using var site = await StartAsync(UnreachableProvider);
        using var browser = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { BaseAddress = site.Address };

        var sentBack = await SendAsync(browser, HttpMethod.Get, $"{Session}/sign-in?returnUrl=%2Forders%2F17%3Ftab%3Dlines");

        await AssertRecordedAsync(("sign-in-failed", sentBack));
    }

    [Fact]
    public async Task APageAndARefusedCursorAreAnsweredAsTheClientReadsThem()
    {
        await using var site = await StartAsync();

        var page = await SendAsync(site.Client, HttpMethod.Get, "/api/orders");
        var refused = await SendAsync(site.Client, HttpMethod.Get, "/api/orders?after=old");

        await AssertRecordedAsync(("page", page), ("bad-cursor", refused));
    }

    [Fact]
    public async Task ProblemsAreAnsweredAsTheClientReadsThem()
    {
        await using var site = await StartAsync();

        var invalid = await SendAsync(site.Client, HttpMethod.Post, "/api/orders");
        var unavailable = await SendAsync(site.Client, HttpMethod.Get, "/api/prices");
        var problems = new JsonArray();
        foreach (var status in (int[])[400, 401, 403, 404, 409, 422, 429, 500, 502, 503, 504])
        {
            problems.Add(await SendAsync(site.Client, HttpMethod.Get, $"/api/refused/{status}"));
        }

        await AssertRecordedAsync(("invalid", invalid), ("unavailable", unavailable), ("problems", problems));
    }

    [Fact]
    public async Task ARequestOverTheLimitIsAnsweredAsTheClientReadsIt()
    {
        await using var site = await StartAsync(permitsPerMinute: 1);
        await SendAsync(site.Client, HttpMethod.Get, "/api/orders");

        var refused = await SendAsync(site.Client, HttpMethod.Get, "/api/orders");

        // The wait depends on when in the minute the test runs.
        var body = refused["body"] as JsonObject ?? throw new InvalidOperationException("The refusal has no body.");
        Assert.Equal(refused["headers"]?["Retry-After"]?.GetValue<string>(), body["retryAfterSeconds"]?.ToJsonString());
        refused["headers"]!["Retry-After"] = "30";
        body["retryAfterSeconds"] = 30;
        await AssertRecordedAsync(("rate-limited", refused));
    }

    // A person edits this file. The client checks the same places, in isOwnPlace.
    [Fact]
    public async Task ThePlacesToReturnToAreTheOnesTheClientTakes()
    {
        var places = JsonElement.Parse(await RepositoryFiles.FileSystem.Files.ReadTextAsync(Path.Combine(Folder, "own-places.json"), Token));

        Assert.All(places.GetProperty("own").EnumerateArray(), place => Assert.True(OwnPlace.Is(place.GetString() ?? string.Empty)));
        Assert.All(places.GetProperty("notOwn").EnumerateArray(), place => Assert.False(OwnPlace.Is(place.GetString() ?? string.Empty)));
    }

    private static async Task AssertRecordedAsync(params (string Name, JsonNode Answer)[] answers)
    {
        var files = RepositoryFiles.FileSystem.Files;
        var changed = new List<string>();
        foreach (var (name, answer) in answers)
        {
            var path = Path.Combine(Folder, $"{name}.json");
            var text = RecordedAnswer.TextOf(answer);
            if (!files.Exists(path) || (await files.ReadTextAsync(path, Token)).ReplaceLineEndings("\n") != text)
            {
                await files.WriteTextAsync(path, text, Token);
                changed.Add($"{name}.json");
            }
        }

        Assert.True(
            changed.Count == 0,
            $"The API no longer answers as {string.Join(", ", changed)} in '{Folder}' said. The files now hold the new answers: run the Angular library's tests, then commit them.");
    }

    private static async Task<JsonObject> SendAsync(HttpClient client, HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        if (url.Contains("/sign-in?", StringComparison.Ordinal))
        {
            request.Headers.Add("Sec-Fetch-Mode", "navigate");
        }

        request.Content = body is null ? null : JsonContent.Create(body);
        using var response = await client.SendAsync(request, Token);
        return await RecordedAnswer.OfAsync(response, Token);
    }

    private static async Task<LoopbackSite> StartAsync(string? provider = null, int permitsPerMinute = 100)
    {
        var site = WebSite.Create(
            app =>
            {
                app.UseWebDefaults();
                var api = app.MapApi();
                api.MapGet("orders", (string? after) => (after is null ? new Page<Order>([new Order(17)], "next") : null).OkOrBadCursor()).AllowAnonymous();
                api.MapPost("orders", () => Problems.Invalid(("email", "taken"), ("items[0].name", "required"), ("email", "tooLong"))).AllowAnonymous();
                api.MapGet("prices", IResult () => throw new ServiceUnavailableException("The prices could not be read.")
                {
                    Code = "pricesUnavailable",
                    RetryAfter = TimeSpan.FromSeconds(5),
                }).AllowAnonymous();
                api.MapGet("refused/{status:int}", (int status) => Problems.Failed(status, "orderShipped")).AllowAnonymous();
            },
            "Development",
            new Dictionary<string, string?>
            {
                ["SignIn:OpenId:ClientId"] = "orders-client",
                ["SignIn:OpenId:Authority"] = provider,
                ["RateLimits:PermitsPerMinute"] = $"{permitsPerMinute}",
            },
            register: builder =>
            {
                builder.AddOpenIdSignIn();
                builder.AddPersonRoles<Administrator>();
                builder.AddSessionDetails<PersonDetails>();
            });
        await site.StartAsync(Token);
        return site;
    }

    private sealed record Order(int Id);

    private sealed record Details(int PersonId);

    private sealed class Administrator : IPersonRoles
    {
        public ValueTask<IReadOnlyCollection<string>> RolesOfAsync(string key, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyCollection<string>>(["reader", "admin"]);
    }

    private sealed class PersonDetails : ISessionDetails
    {
        public ValueTask<object?> DetailsOfAsync(ClaimsPrincipal person, CancellationToken cancellationToken) =>
            ValueTask.FromResult<object?>(new Details(7));
    }
}
