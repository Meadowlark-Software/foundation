using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SignOutEverywhereTests : IAsyncLifetime
{
    private const string Session = "/api/session";
    private const string Orders = "/api/orders";
    private const string SignIn = "/api/test-sign-in";
    private const string Ada = "person-17";
    private const string Grace = "person-23";

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero));
    private readonly SharedCache _cache = new();
    private readonly IDataProtectionProvider _keys = new EphemeralDataProtectionProvider();
    private readonly LoopbackSite _first;
    private readonly LoopbackSite _second;

    public SignOutEverywhereTests()
    {
        _first = Instance();
        _second = Instance();
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _first.StartAsync(Token);
        await _second.StartAsync(Token);
    }

    public async ValueTask DisposeAsync()
    {
        await _first.DisposeAsync();
        await _second.DisposeAsync();
    }

    [Fact]
    public async Task SigningOutOnOneInstanceEndsACopyOfTheSessionOnAnother()
    {
        var cookie = await SignInAsync(_first, Ada);
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, cookie));
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.NoContent, await SignOutAsync(_first, cookie));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(_second, Orders, cookie));
    }

    [Fact]
    public async Task SigningOutEndsThePersonsOtherSessionsButNotTheirNextNorAnotherPersons()
    {
        var phone = await SignInAsync(_first, Ada);
        var laptop = await SignInAsync(_second, Ada);
        var someoneElse = await SignInAsync(_second, Grace);
        _time.Advance(TimeSpan.FromMinutes(1));

        await SignOutAsync(_first, phone);
        _time.Advance(TimeSpan.FromSeconds(1));
        var next = await SignInAsync(_first, Ada);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(_second, Orders, laptop));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, next));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, someoneElse));
    }

    [Fact]
    public async Task SigningAPersonOutEverywhereEndsTheirSessionsOnEveryInstance()
    {
        var cookie = await SignInAsync(_first, Ada);
        _time.Advance(TimeSpan.FromMinutes(1));

        await _first.Services.GetRequiredService<IPersonSignOuts>().SignOutEverywhereAsync(Ada, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(_first, Orders, cookie));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(_second, Orders, cookie));
    }

    [Fact]
    public void SignOutsAnAppRegistersFirstAreKept()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        var own = Substitute.For<IPersonSignOuts>();
        builder.Services.AddSingleton(own);

        builder.AddCookieSignIn();

        using var provider = builder.Services.BuildServiceProvider();
        Assert.Same(own, provider.GetRequiredService<IPersonSignOuts>());
    }

    // An IPersonSignOuts that ends the sessions itself, such as the Postgres one, does not need the cache.
    [Fact]
    public async Task APersonSigningOutIsSignedOutThroughTheAppsOwnSignOutsAndTheCacheIsLeftAlone()
    {
        var own = Substitute.For<IPersonSignOuts>();
        await using var site = Instance(builder => builder.Services.AddScoped(_ => own));
        await site.StartAsync(Token);
        var cookie = await SignInAsync(site, Ada);

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(site, Orders, cookie));
        Assert.Equal(HttpStatusCode.NoContent, await SignOutAsync(site, cookie));

        await own.Received(1).SignOutEverywhereAsync(Ada, Arg.Any<CancellationToken>());
        Assert.Equal(0, _cache.Reads);
        Assert.Null(_cache.LastExpiry);
    }

    [Fact]
    public async Task ASessionSignedInAtTheMomentOfASignOutStands()
    {
        await _first.Services.GetRequiredService<IPersonSignOuts>().SignOutEverywhereAsync(Ada, Token);

        var replacing = await SignInAsync(_first, Ada);

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, replacing));
    }

    [Fact]
    public async Task RefusingASessionSignedInBeforeASignOutRecordsNoSignOutOfItsOwn()
    {
        var old = await SignInAsync(_first, Ada);
        _time.Advance(TimeSpan.FromMinutes(1));
        await _first.Services.GetRequiredService<IPersonSignOuts>().SignOutEverywhereAsync(Ada, Token);
        _time.Advance(TimeSpan.FromMinutes(1));
        var next = await SignInAsync(_first, Ada);
        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(_second, Orders, old));

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, next));
    }

    [Fact]
    public async Task ASignOutIsKeptForAsLongAsASessionCanLast()
    {
        var cookie = await SignInAsync(_first, Ada);

        await SignOutAsync(_first, cookie);

        Assert.Equal(new SignInSettings().MaxAge, _cache.LastExpiry);
    }

    [Fact]
    public async Task WithTheCacheOutOfReachASessionStandsByItsAgeAndSigningOutStillClearsTheBrowsersCookie()
    {
        var cookie = await SignInAsync(_first, Ada);
        _cache.OutOfReach = true;

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, cookie));
        Assert.Contains(_second.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning && logged.Exception is IOException);

        using var request = new HttpRequestMessage(HttpMethod.Delete, Session);
        request.Headers.Add("Cookie", cookie);
        using var signedOut = await _first.Client.SendAsync(request, Token);
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", signedOut.Headers.GetValues("Set-Cookie").Single(), StringComparison.Ordinal);
        Assert.Contains(_first.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Error && logged.Exception is IOException);
    }

    [Fact]
    public async Task ACacheThatCancelsItsOwnCallLetsTheSessionStand()
    {
        var cookie = await SignInAsync(_first, Ada);
        _cache.CancelsItself = true;

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, cookie));
        Assert.Contains(_second.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning && logged.Exception is TaskCanceledException);
    }

    [Fact]
    public async Task AHangingCacheCostsOneRequestATimeoutAndTheNextFewNothingUntilItIsTriedAgain()
    {
        var cookie = await SignInAsync(_first, Ada);
        _cache.Hangs = true;

        var waiting = StatusOfAsync(_second, Orders, cookie);
        while (!waiting.IsCompleted)
        {
            _time.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System, Token);
        }

        Assert.Equal(HttpStatusCode.OK, await waiting);
        Assert.Contains(_second.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning && logged.Exception is TimeoutException);
        var reads = _cache.Reads;

        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, cookie));
        Assert.Equal(reads, _cache.Reads);

        _cache.Hangs = false;
        _time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.OK, await StatusOfAsync(_second, Orders, cookie));
        Assert.Equal(reads + 1, _cache.Reads);
    }

    [Fact]
    public async Task OutsideDevelopmentKeepingSignOutsInTheProcessIsLoggedAsTheAppStartsAndASharedCacheIsNot()
    {
        await using var alone = WebSite.Create(app => app.UseWebDefaults(), register: builder => builder.AddCookieSignIn());
        await alone.StartAsync(Token);

        Assert.Contains(alone.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning && logged.Message.Contains("only on this instance", StringComparison.Ordinal));
        Assert.DoesNotContain(_first.Logs.GetSnapshot(), logged => logged.Message.Contains("only on this instance", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SigningAPersonOutEverywhereWithTheCacheOutOfReachSaysSo()
    {
        _cache.OutOfReach = true;

        await Assert.ThrowsAsync<IOException>(() => _first.Services.GetRequiredService<IPersonSignOuts>().SignOutEverywhereAsync(Ada, Token));
    }

    [Fact]
    public async Task ARecordThatIsNotATimeRefusesTheSession()
    {
        var cookie = await SignInAsync(_first, Ada);
        await _cache.SetStringAsync("Meadowlark.Foundation.Web:signed-out:" + Ada, "yesterday", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, await StatusOfAsync(_second, Orders, cookie));
        Assert.Contains(_second.Logs.GetSnapshot(), logged => logged.Level == LogLevel.Warning && logged.Message.Contains("yesterday", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WithoutACacheOfItsOwnTheAppKeepsSignOutsInItsProcessAndOneRegisteredAfterSignInIsUsed()
    {
        var alone = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        alone.AddCookieSignIn();
        await using (var services = alone.Services.BuildServiceProvider())
        {
            Assert.IsType<MemoryDistributedCache>(services.GetRequiredService<IDistributedCache>());
        }

        var shared = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        shared.AddCookieSignIn();
        shared.Services.AddSingleton<IDistributedCache>(_cache);
        await using (var services = shared.Services.BuildServiceProvider())
        {
            Assert.Same(_cache, services.GetRequiredService<IDistributedCache>());
        }
    }

    private static string? CookieOf(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies.Single().Split(';')[0] : null;

    private static async Task<string> SignInAsync(LoopbackSite site, string person)
    {
        using var response = await site.Client.PostAsync($"{SignIn}?person={person}", null, Token);
        return CookieOf(response) ?? throw new InvalidOperationException("Signing in set no cookie.");
    }

    private static async Task<HttpStatusCode> SignOutAsync(LoopbackSite site, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, Session);
        request.Headers.Add("Cookie", cookie);
        using var response = await site.Client.SendAsync(request, Token);
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> StatusOfAsync(LoopbackSite site, string path, string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", cookie);
        using var response = await site.Client.SendAsync(request, Token);
        return response.StatusCode;
    }

    private LoopbackSite Instance(Action<WebApplicationBuilder>? register = null) =>
        WebSite.Create(
            app =>
            {
                app.UseProblemAnswers();
                app.UseRouting();
                app.UseAuthentication();
                app.UseAuthorization();
                app.MapPost(SignIn, (HttpContext context, string person) => context.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, person), new Claim(ClaimTypes.Name, "ada")],
                        CookieAuthenticationDefaults.AuthenticationScheme)))).AllowAnonymous();
                app.MapGet(Orders, () => TypedResults.Ok(Array.Empty<string>()));
                app.MapSession("api/session");
            },
            register: builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(_time);
                register?.Invoke(builder);
                builder.AddCookieSignIn();
                builder.Services.AddSingleton<IDistributedCache>(_cache);
                builder.Services.AddSingleton(_keys);
            });

    // Shared by every instance, as Redis would be.
    private sealed class SharedCache : IDistributedCache
    {
        private readonly MemoryDistributedCache _inner = new(Options.Create(new MemoryDistributedCacheOptions()));

        public bool OutOfReach { get; set; }

        public bool CancelsItself { get; set; }

        public bool Hangs { get; set; }

        public TimeSpan? LastExpiry { get; private set; }

        public int Reads { get; private set; }

        public byte[]? Get(string key) => Reach()._inner.Get(key);

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            Reads++;
            return Hangs ? new TaskCompletionSource<byte[]?>().Task : Reach()._inner.GetAsync(key, token);
        }

        public void Refresh(string key) => Reach()._inner.Refresh(key);

        public Task RefreshAsync(string key, CancellationToken token = default) => Reach()._inner.RefreshAsync(key, token);

        public void Remove(string key) => Reach()._inner.Remove(key);

        public Task RemoveAsync(string key, CancellationToken token = default) => Reach()._inner.RemoveAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            LastExpiry = options.AbsoluteExpirationRelativeToNow;
            Reach()._inner.Set(key, value, options);
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            LastExpiry = options.AbsoluteExpirationRelativeToNow;
            return Reach()._inner.SetAsync(key, value, options, token);
        }

        private SharedCache Reach() =>
            OutOfReach ? throw new IOException("The cache is out of reach.")
            : CancelsItself ? throw new TaskCanceledException("The cache's own call timed out.")
            : this;
    }
}
