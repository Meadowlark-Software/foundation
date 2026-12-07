using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SessionCookieTests
{
    private const string OwnName = "session";
    private const string ParentDomain = "example.com";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("Cookie.Name", "Cookie.Name is 'session', expected '__Host-session'")]
    [InlineData("Cookie.Path", "Cookie.Path is '/api', expected '/'")]
    [InlineData("Cookie.Domain", "Cookie.Domain is 'example.com', expected not set")]
    [InlineData("Cookie.SecurePolicy", "Cookie.SecurePolicy is 'SameAsRequest', expected 'Always'")]
    [InlineData("Cookie.HttpOnly", "Cookie.HttpOnly is 'False', expected 'True'")]
    [InlineData("Cookie.SameSite", "Cookie.SameSite is 'Lax', expected 'Strict'")]
    public async Task ACookieOptionThatKeepsTheSessionToThisHostCannotBeChanged(string option, string named)
    {
        var refused = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            StartAsync(register => register.AddCookieSignIn(options => Change(options, option))));

        Assert.Contains(named, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryChangeIsNamedAtOnce()
    {
        var refused = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            StartAsync(register => register.AddCookieSignIn(options =>
            {
                Change(options, "Cookie.Name");
                Change(options, "Cookie.SameSite");
            })));

        Assert.Contains("Cookie.Name is 'session'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("Cookie.SameSite is 'Lax'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChangeMadeAfterSignInWasAddedIsRefusedToo()
    {
        var refused = await Assert.ThrowsAsync<OptionsValidationException>(() =>
            StartAsync(register =>
            {
                register.AddCookieSignIn();
                register.Services.PostConfigure<CookieAuthenticationOptions>(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    options => Change(options, "Cookie.Domain"));
            }));

        Assert.Contains("Cookie.Domain is 'example.com'", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EventsAndTheCookiesOtherOptionsMayBeSet()
    {
        var error = await Record.ExceptionAsync(() =>
            StartAsync(register => register.AddCookieSignIn(options =>
            {
                options.Events.OnValidatePrincipal = _ => Task.CompletedTask;
                options.Cookie.IsEssential = true;
            })));

        Assert.Null(error);
    }

    private static void Change(CookieAuthenticationOptions options, string option)
    {
        switch (option)
        {
            case "Cookie.Name":
                options.Cookie.Name = OwnName;
                break;
            case "Cookie.Path":
                options.Cookie.Path = "/api";
                break;
            case "Cookie.Domain":
                options.Cookie.Domain = ParentDomain;
                break;
            case "Cookie.SecurePolicy":
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                break;
            case "Cookie.HttpOnly":
                options.Cookie.HttpOnly = false;
                break;
            case "Cookie.SameSite":
                options.Cookie.SameSite = SameSiteMode.Lax;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(option), option, "expected a cookie option the test knows");
        }
    }

    private static async Task StartAsync(Action<WebApplicationBuilder> register)
    {
        await using var site = WebSite.Create(app => app.UseWebDefaults(), register: register);
        await site.StartAsync(Token);
    }
}
