using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

// Each test makes a few requests to this machine, and each client needs cookies of its own, which a factory's pooled
// handlers would share.
// ReSharper disable ShortLivedHttpClient

namespace Meadowlark.Foundation.Web.Tests;

public sealed class LoopbackCookiesTests : IAsyncLifetime
{
    private const string Session = "__Host-session";

    private static readonly DateTimeOffset SessionEnds = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private readonly LoopbackSite _site = WebSite.Create(app =>
    {
        app.UseWebDefaults(new WebPipeline { ServesClientFiles = false });
        app.MapPost("/sign-in", (HttpContext context) =>
        {
            context.Response.Cookies.Append(Session, "ada", new CookieOptions { Secure = true, HttpOnly = true, Path = "/" });
            return TypedResults.NoContent();
        });
        app.MapDelete("/sign-in", (HttpContext context) =>
        {
            context.Response.Cookies.Delete(Session, new CookieOptions { Secure = true, Path = "/" });
            return TypedResults.NoContent();
        });
        app.MapPost("/sign-in-until", (HttpContext context) =>
        {
            context.Response.Cookies.Append(Session, "ada", new CookieOptions { Secure = true, Path = "/", Expires = SessionEnds });
            return TypedResults.NoContent();
        });
        app.MapGet("/who", (HttpContext context) => context.Request.Cookies[Session] ?? "no one");
        app.MapGet("/away", () => TypedResults.Redirect("/who"));
    });

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _site.StartAsync(Token);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task ASecureCookieIsKeptOverLoopbackHttpAndSentBack()
    {
        var client = _site.ClientKeepingCookies();

        using var signIn = await client.PostAsync("/sign-in", content: null, Token);

        Assert.Equal("ada", await client.GetStringAsync("/who", Token));
    }

    [Fact]
    public async Task ACookieTheSiteClearsIsForgotten()
    {
        var cookies = new LoopbackCookies();
        using var client = new HttpClient(cookies);
        client.BaseAddress = _site.Address;
        using var signIn = await client.PostAsync("/sign-in", content: null, Token);
        var kept = cookies[Session];

        using var signOut = await client.DeleteAsync("/sign-in", Token);

        Assert.Equal("ada", kept);
        Assert.Null(cookies[Session]);
        Assert.Equal("no one", await client.GetStringAsync("/who", Token));
    }

    [Fact]
    public async Task EachClientKeepsItsOwnCookies()
    {
        var ada = _site.ClientKeepingCookies();
        var someoneElse = _site.ClientKeepingCookies();

        using var signIn = await ada.PostAsync("/sign-in", content: null, Token);

        Assert.Equal("no one", await someoneElse.GetStringAsync("/who", Token));
    }

    [Fact]
    public async Task ARedirectIsAnsweredAsItIsNotFollowed()
    {
        using var away = await _site.ClientKeepingCookies().GetAsync("/away", Token);

        Assert.Equal(HttpStatusCode.Redirect, away.StatusCode);
    }

    [Fact]
    public async Task ACookieWhoseExpiryIsPastIsForgottenAndOneStillToComeIsKept()
    {
        var clock = new FakeTimeProvider(SessionEnds.AddMinutes(-1));
        var cookies = new LoopbackCookies(clock);
        using var client = new HttpClient(cookies);
        client.BaseAddress = _site.Address;
        using (await client.PostAsync("/sign-in", content: null, Token))
        {
        }

        using (await client.PostAsync("/sign-in-until", content: null, Token))
        {
        }

        var keptBefore = cookies[Session];
        clock.Advance(TimeSpan.FromMinutes(2));
        using (await client.PostAsync("/sign-in-until", content: null, Token))
        {
        }

        Assert.Equal("ada", keptBefore);
        Assert.Null(cookies[Session]);
    }

    // Before, every kept cookie, the session's included, went to whatever host a request named.
    [Fact]
    public async Task NoCookieIsSentToNorKeptFromAnAddressThatIsNotLoopback()
    {
        var answers = new RecordingHandler();
        var cookies = new LoopbackCookies(answers, TimeProvider.System);
        using var client = new HttpClient(cookies);
        answers.Sets = "ada";
        using (await client.GetAsync(new Uri("http://127.0.0.1:9/sign-in"), Token))
        {
        }

        answers.Sets = "mallory";
        using (await client.GetAsync(new Uri("https://tools.example.com/who"), Token))
        {
        }

        Assert.Null(answers.Cookie);
        Assert.Equal("ada", cookies[Session]);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public string? Cookie { get; private set; }

        public string Sets { get; set; } = string.Empty;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Cookie = request.Headers.TryGetValues("Cookie", out var sent) ? string.Join("; ", sent) : null;
            var answer = new HttpResponseMessage(HttpStatusCode.OK);
            answer.Headers.Add("Set-Cookie", $"{Session}={Sets}; Secure; Path=/");
            return Task.FromResult(answer);
        }
    }
}
