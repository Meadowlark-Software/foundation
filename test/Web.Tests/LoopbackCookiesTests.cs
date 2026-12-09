using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class LoopbackCookiesTests : IAsyncLifetime
{
    private const string Session = "__Host-session";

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
        using var client = new HttpClient(cookies) { BaseAddress = _site.Address };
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
}
