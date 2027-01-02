using System.Net;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Web.SignIn.Native;

// Runs an app that uses the packages, and checks what it answers. scripts/check-native.sh publishes this program with native
// AOT and runs it; the same answers are expected from both. It exits with the number of wrong answers.
var console = new ProcessConsole();
var answers = new Answers(console);
using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1), TimeProvider.System);
var token = timeout.Token;

await using (var app = OrdersApp.Create("Development", new Dictionary<string, string?>()))
{
    await app.StartAsync(token);
    using var browser = Answers.Browser(app);

    await answers.ExpectAsync(browser, "POST /api/session/development", HttpStatusCode.BadRequest, "required", """{"name":""}""", token);
    await answers.ExpectAsync(browser, "GET /api/jobs", HttpStatusCode.Unauthorized, "\"status\":401", cancellationToken: token);
    await answers.ExpectAsync(browser, "POST /api/session/development", HttpStatusCode.OK, "\"name\":\"Ada\"", """{"name":"Ada"}""", token);
    await answers.ExpectAsync(browser, "GET /api/session", HttpStatusCode.OK, "\"house\":\"home\"", cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/session", HttpStatusCode.OK, "\"roles\":[\"admin\"]", cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/jobs", HttpStatusCode.OK, "\"name\":\"tidy\"", cancellationToken: token);

    await answers.ExpectAsync(
        browser, "POST /api/orders", HttpStatusCode.OK, "\"count\":2", """{"customer":"Ada","lines":[{"item":"tea","count":2}],"gift":null}""", token);
    const string BrokenOrder = """{"customer":"","lines":[{"item":"tea","count":2},{"item":"toolong","count":99}],"gift":{"item":"tea","count":0},"extras":{"Iced":{"item":"tea","count":0}}}""";
    foreach (var error in (string[])
        ["\"customer\":[\"required\"]", "\"lines[1].item\":[\"tooLong\"]", "\"lines[1].count\":[\"outOfRange\"]", "\"gift.count\":[\"outOfRange\"]", "\"extras[Iced].count\":[\"outOfRange\"]"])
    {
        await answers.ExpectAsync(browser, "POST /api/orders", HttpStatusCode.BadRequest, error, BrokenOrder, token);
    }

    await answers.ExpectAsync(browser, "POST /api/orders", HttpStatusCode.BadRequest, "\"status\":400", """{"customer":"Ada"}""", token);
    await answers.ExpectAsync(browser, "POST /api/stays", HttpStatusCode.BadRequest, "\"to\":[\"beforeFrom\"]", """{"from":5,"to":2}""", token);
    await answers.ExpectAsync(browser, "GET /api/pages?size=99", HttpStatusCode.BadRequest, "\"size\":[\"outOfRange\"]", cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/pages?size=2", HttpStatusCode.NoContent, cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/tenant", HttpStatusCode.OK, "north", cancellationToken: token);
    await answers.ExpectAsync(browser, "POST /api/paints", HttpStatusCode.OK, "\"color\":\"Blue\"", """{"color":"Blue"}""", token);
    await answers.ExpectAsync(browser, "GET /api/broken", HttpStatusCode.InternalServerError, "\"status\":500", cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/unavailable", HttpStatusCode.ServiceUnavailable, "\"status\":503", cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/nothing", HttpStatusCode.NotFound, "\"status\":404", cancellationToken: token);
    await answers.ExpectAsync(browser, "DELETE /api/session", HttpStatusCode.NoContent, cancellationToken: token);
    await answers.ExpectAsync(browser, "GET /api/jobs", HttpStatusCode.Unauthorized, cancellationToken: token);
}

foreach (var (allowed, isLetIn) in new[] { ("ada@example.com", true), ("grace@example.com", false) })
{
    await using var provider = new FakeProvider("ada@example.com", TimeProvider.System);
    await provider.StartAsync(token);

    // Development, where a provider without HTTPS is allowed.
    await using var app = OrdersApp.Create("Development", new Dictionary<string, string?>
    {
        ["SignIn:IdleTimeout"] = "00:20:00",
        ["SignIn:OpenId:Authority"] = provider.Issuer,
        ["SignIn:OpenId:ClientId"] = "orders-client",
        ["SignIn:OpenId:ClientSecret"] = "not-a-real-secret",
        ["SignIn:OpenId:AllowedPeople:0"] = allowed,
    });
    await app.StartAsync(token);
    using var browser = Answers.Browser(app);
    using var atProvider = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { BaseAddress = new Uri(provider.Issuer) };

    var toProvider = await answers.ExpectAsync(
        browser, "GET /api/session/sign-in?returnUrl=%2Forders", HttpStatusCode.Redirect, "code_challenge_method=S256", cancellationToken: token);
    var back = await answers.ExpectAsync(atProvider, $"GET {toProvider}", HttpStatusCode.Redirect, "/signin-oidc", cancellationToken: token);
    await answers.ExpectAsync(browser, $"GET {back}", HttpStatusCode.Redirect, "/orders", cancellationToken: token);
    if (isLetIn)
    {
        await answers.ExpectAsync(browser, "GET /api/session", HttpStatusCode.OK, "\"name\":\"Ada Lovelace\"", cancellationToken: token);
    }

    await answers.ExpectAsync(browser, "GET /api/jobs", isLetIn ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, cancellationToken: token);
}

// Settings are read, and a wrong one stops the start.
var production = new Dictionary<string, string?>
{
    ["SignIn:OpenId:Authority"] = "https://id.example",
    ["SignIn:OpenId:ClientId"] = "orders-client",
    ["SignIn:OpenId:ClientSecret"] = "not-a-real-secret",
};
foreach (var (key, value, problem) in new[]
{
    ("Hsts:Nonsense", "1", "Hsts:Nonsense is not a setting HstsSettings reads"),
    ("RateLimits:PermitsPerMinute", "0", "RateLimits:PermitsPerMinute must be"),
    ("RateLimits:PermitsPerMinute", "many", "The value of RateLimits:PermitsPerMinute is not a valid"),
    ("SignIn:Nonsense", "1", "SignIn:Nonsense is not a setting SignInSettings reads"),
    ("SignIn:OpenId:Nonsense", "1", "SignIn:OpenId:Nonsense is not a setting OpenIdSignInSettings reads"),
})
{
    await answers.ExpectRefusalAsync(
        $"{key}={value}", async () => await OrdersApp.Create("Production", new Dictionary<string, string?>(production) { [key] = value }).DisposeAsync(), problem);
}

// A type whose rules may be missing stops the start.
await answers.ExpectRefusalAsync(
    "a type in no JSON context",
    async () =>
    {
        await using var app = OrdersApp.Create(
            "Production", production, api => api.MapGet("offsets", (Offset offset) => TypedResults.NoContent()).AllowAnonymous());
        await app.StartAsync(token);
    },
    "[JsonSerializable(typeof(Offset))]");

await console.Out.WriteLineAsync($"{answers.Checked} answers checked, {answers.Wrong} wrong.");
return answers.Wrong;
