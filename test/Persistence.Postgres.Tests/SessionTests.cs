using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Sessions;
using Meadowlark.Foundation.Web;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class DoorContext : DbContext
{
    public const string Schema = "door";

    public DoorContext(DbContextOptions<DoorContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema).HasSessions();
}

public sealed class SessionTests : IAsyncLifetime
{
    private const string Session = "/api/session";
    private const string Orders = "/api/orders";
    private const string Ada = "ada";
    private const string Grace = "grace";

    // Holds '@', which base64 never does, so finding it in a protected ticket cannot be chance.
    private const string AdaByEmail = "ada@example.com";

    private readonly PostgresServer _server;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
    private readonly IDataProtectionProvider _keys = new EphemeralDataProtectionProvider();
    private LoopbackSite? _site;
    private LoopbackSite? _second;

    public SessionTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private LoopbackSite Site => _site ?? throw new InvalidOperationException("The site starts in InitializeAsync.");

    // Another instance of the service, which shares only the database and the keys.
    private LoopbackSite Second => _second ?? throw new InvalidOperationException("The second instance starts in InitializeAsync.");

    public async ValueTask InitializeAsync()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        _site = Instance(database);
        _second = Instance(database);

        await using (var scope = Site.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<DoorContext>().Database.EnsureCreatedAsync(Token);
        }

        await Site.StartAsync(Token);
        await Second.StartAsync(Token);
    }

    public async ValueTask DisposeAsync()
    {
        if (_site is not null)
        {
            await _site.DisposeAsync();
        }

        if (_second is not null)
        {
            await _second.DisposeAsync();
        }
    }

    [Fact]
    public async Task TheCookieHoldsOnlyAKeyAndThePersonIsKeptProtected()
    {
        var cookie = await SignInAsync(AdaByEmail);

        var row = Assert.Single(await RowsAsync());
        Assert.Equal(AdaByEmail, row.Person);
        Assert.DoesNotContain(AdaByEmail, row.Ticket, StringComparison.Ordinal);
        Assert.DoesNotContain(AdaByEmail, Uri.UnescapeDataString(cookie), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));
    }

    // A ticket could be read from any row, so someone able to write to the table could take over anyone's session.
    [Fact]
    public async Task ATicketCopiedToAnotherSessionSignsNoOneIn()
    {
        var ada = await SignInAsync(Ada);
        var grace = await SignInAsync(Grace);
        await using (var scope = Site.Services.CreateAsyncScope())
        {
            var sessions = scope.ServiceProvider.GetRequiredService<DoorContext>().Set<SessionRow>();
            var tickets = await sessions.AsNoTracking().ToDictionaryAsync(row => row.Person ?? string.Empty, row => row.Ticket, Token);
            await sessions.Where(row => row.Person == Grace).ExecuteUpdateAsync(row => row.SetProperty(session => session.Ticket, tickets[Ada]), Token);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, grace));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, ada));
    }

    [Fact]
    public async Task EndingASessionEndsItForACopyOfTheCookieToo()
    {
        var cookie = await SignInAsync(Ada);
        var copy = cookie;

        using var signOut = new HttpRequestMessage(HttpMethod.Delete, Session);
        signOut.Headers.Add("Cookie", cookie);
        using var signedOut = await Site.Client.SendAsync(signOut, Token);

        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, copy));
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task EndingEverySessionOfAPersonEndsThemInEveryBrowserAndNoOneElses()
    {
        var phone = await SignInAsync(Ada);
        var laptop = await SignInAsync(Ada);
        var grace = await SignInAsync(Grace);

        using var ended = await Site.Client.PostAsync($"/api/test-end-all/{Ada}", null, Token);

        Assert.Equal(HttpStatusCode.OK, ended.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, phone));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, laptop));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, grace));
    }

    // Sign-outs were kept in the process unless the service added a shared cache, though every session was in the database.
    [Fact]
    public async Task SigningOutEndsThePersonsOtherSessionsOnEveryInstanceWithNoSharedCache()
    {
        var phone = await SignInAsync(Ada);
        var laptop = await SignInAsync(Ada);
        var grace = await SignInAsync(Grace);
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, laptop, Second));

        using var signOut = new HttpRequestMessage(HttpMethod.Delete, Session);
        signOut.Headers.Add("Cookie", phone);
        using var signedOut = await Site.Client.SendAsync(signOut, Token);

        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, laptop, Second));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, grace, Second));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, await SignInAsync(Ada), Second));
        Assert.DoesNotContain(Site.Logs.GetSnapshot(), logged => logged.Message.Contains("only on this instance", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePostgresSignOutsAreUsedWhicheverIsRegisteredFirst(bool sessionsFirst)
    {
        var builder = TestHosts.Builder("Host=localhost");
        builder.AddPostgresContext<DoorContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });
        if (sessionsFirst)
        {
            builder.AddPostgresSessions<DoorContext>();
            builder.AddCookieSignIn();
        }
        else
        {
            builder.AddCookieSignIn();
            builder.AddPostgresSessions<DoorContext>();
        }

        using var provider = builder.Services.BuildServiceProvider();

        Assert.IsType<ContextPersonSignOuts<DoorContext>>(Assert.Single(provider.GetServices<IPersonSignOuts>()));
    }

    [Fact]
    public async Task SigningOutAPersonWithNoKeyIsRefusedRatherThanEndingNothing() =>
        await Assert.ThrowsAsync<ArgumentException>(
            () => Site.Services.GetRequiredService<IPersonSignOuts>().SignOutEverywhereAsync(string.Empty, Token));

    // The cookie handler would give the session a request carries to whoever signs in, under the key the old cookie holds.
    [Theory]
    [InlineData(Grace)]
    [InlineData(Ada)]
    public async Task SigningInOnALiveSessionEndsItAndGivesANewKey(string next)
    {
        var planted = await SignInAsync(Ada);

        var cookie = await SignInAsync(next, planted);

        Assert.NotEqual(planted, cookie);
        Assert.Equal(next, Assert.Single(await RowsAsync()).Person);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, planted));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));
    }

    [Theory]
    [InlineData(Grace)]
    [InlineData(Ada)]
    public async Task SigningInOnALiveSessionLeavesItsPersonSignedInElsewhere(string next)
    {
        var phone = await SignInAsync(Ada);
        var laptop = await SignInAsync(Ada);
        _time.Advance(TimeSpan.FromMinutes(1));

        await SignInAsync(next, phone);

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, laptop));
    }

    [Fact]
    public async Task SigningOutBeforeSigningInStillWorks()
    {
        var planted = await SignInAsync(Ada);

        var cookie = await SignInAsync(Grace, planted, "/api/test-sign-out-and-in");

        Assert.Equal(Grace, Assert.Single(await RowsAsync()).Person);
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));
    }

    // A cookie scheme of the app's own still renews a session for someone else, and ending theirs must then find it.
    [Fact]
    public async Task RenewingASessionForSomeoneElseMovesItToThem()
    {
        var store = Site.Services.GetRequiredService<ContextTicketStore<DoorContext>>();
        var key = await store.StoreAsync(Ticket(Ada), Token);

        await store.RenewAsync(key, Ticket(Grace), Token);

        Assert.Equal(Grace, Assert.Single(await RowsAsync()).Person);
    }

    [Fact]
    public async Task UsePastHalfwayRenewsTheKeptSession()
    {
        var cookie = await SignInAsync(Ada);

        _time.Advance(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));

        _time.Advance(TimeSpan.FromMinutes(40));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, cookie));
    }

    [Fact]
    public async Task TheSweeperRemovesALapsedSessionButNotALiveOne()
    {
        var lapsing = await SignInAsync(Ada);
        _time.Advance(TimeSpan.FromMinutes(50));
        var live = await SignInAsync(Grace);
        _time.Advance(TimeSpan.FromMinutes(20));

        await using var scope = Site.Services.CreateAsyncScope();
        var sweeper = ActivatorUtilities.CreateInstance<SessionSweeperJob<DoorContext>>(scope.ServiceProvider);
        var pass = await sweeper.RunPassAsync(Token);

        Assert.Equal("1 expired sessions removed", pass.Summary);
        Assert.Equal(Grace, Assert.Single(await RowsAsync()).Person);
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(Orders, lapsing));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(Orders, live));
    }

    [Fact]
    public async Task RenewingAnEndedSessionDoesNotBringItBack()
    {
        var store = Site.Services.GetRequiredService<ContextTicketStore<DoorContext>>();
        var ticket = Ticket(Ada);
        var key = await store.StoreAsync(ticket, Token);
        await store.RemoveAsync(key, Token);

        await store.RenewAsync(key, ticket, Token);

        Assert.Null(await store.RetrieveAsync(key, Token));
        Assert.Empty(await RowsAsync());
    }

    [Theory]
    [InlineData(ClaimTypes.NameIdentifier, "7f3a", "7f3a")]
    [InlineData(ClaimTypes.Email, "ada@example.com", Ada)]
    public void ThePersonIsTheirIdentifierElseTheirName(string claimType, string value, string expected)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, Ada), new Claim(claimType, value)],
            CookieAuthenticationDefaults.AuthenticationScheme));

        Assert.Equal(expected, ContextTicketStore<DoorContext>.PersonOf(principal));
    }

    [Fact]
    public void SessionsAreKeptInOneContextOnly()
    {
        var builder = TestHosts.Builder("Host=localhost");
        builder.AddPostgresContext<DoorContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });
        builder.AddPostgresSessions<DoorContext>();

        Assert.Throws<InvalidOperationException>(() => builder.AddPostgresSessions<DoorContext>());
    }

    private static ClaimsPrincipal Principal(string person) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.Name, person)], CookieAuthenticationDefaults.AuthenticationScheme));

    private LoopbackSite Instance(string database) =>
        new(new LoopbackSiteOptions
        {
            // The sweeper is off so that tests run its passes themselves, not whenever the clock moves.
            Settings = new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{TestHosts.OrdersConnection}"] = database,
                [$"Jobs:{SessionHostApplicationBuilderExtensions.SweeperJobName}:Enabled"] = "false",
            },
            Register = builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(_time);
                builder.Services.AddSingleton(_keys);
                builder.AddPostgresContext<DoorContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });
                builder.AddPostgresSessions<DoorContext>();
                builder.AddWebDefaults();
                builder.AddCookieSignIn();
            },
            Pipeline = app =>
            {
                app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
                app.MapPost("/api/test-sign-in/{person}", SignInPersonAsync).AllowAnonymous();
                app.MapPost("/api/test-sign-out-and-in/{person}", SignOutAndInAsync).AllowAnonymous();
                app.MapPost("/api/test-end-all/{person}", (string person, IPersonSignOuts signOuts) => signOuts.SignOutEverywhereAsync(person, CancellationToken.None))
                    .AllowAnonymous();
                app.MapGet(Orders, () => TypedResults.Ok(Array.Empty<string>()));
                app.MapApi();
            },
        });

    private AuthenticationTicket Ticket(string person) =>
        new(Principal(person), new AuthenticationProperties { ExpiresUtc = _time.GetUtcNow().AddHours(1) }, CookieAuthenticationDefaults.AuthenticationScheme);

    private static Task SignInPersonAsync(HttpContext context, string person) =>
        context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, Principal(person));

    private static async Task SignOutAndInAsync(HttpContext context, string person)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await SignInPersonAsync(context, person);
    }

    private async Task<string> SignInAsync(string person, string? cookie = null, string path = "/api/test-sign-in")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{path}/{person}");
        if (cookie is not null)
        {
            request.Headers.Add("Cookie", cookie);
        }

        using var response = await Site.Client.SendAsync(request, Token);
        // Signing out first also sets a cookie that clears the old one, before the one that holds the new key.
        return response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.Last().Split(';')[0]
            : throw new InvalidOperationException("Signing in set no cookie.");
    }

    private async Task<HttpStatusCode> StatusOfAsync(string path, string cookie, LoopbackSite? site = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", cookie);
        using var response = await (site ?? Site).Client.SendAsync(request, Token);
        return response.StatusCode;
    }

    private async Task<List<SessionRow>> RowsAsync()
    {
        await using var scope = Site.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DoorContext>().Set<SessionRow>().AsNoTracking().ToListAsync(Token);
    }
}
