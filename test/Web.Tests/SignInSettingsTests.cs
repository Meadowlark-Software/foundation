using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SignInSettingsTests
{
    [Theory]
    [InlineData("00:00:00", "12:00:00")]
    [InlineData("13:00:00", "12:00:00")]
    public void AnIdleTimeoutThatIsNotAboveZeroOrIsLongerThanTheAgeLimitStopsTheStart(string idleTimeout, string maxAge)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SignIn:IdleTimeout"] = idleTimeout,
            ["SignIn:MaxAge"] = maxAge,
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddCookieSignIn());

        Assert.Contains("SignIn:IdleTimeout must be above zero", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EventsAServiceSetBeforeSignInWasAddedRunWithThePackages()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        var signedIn = false;
        builder.Services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options =>
            options.Events.OnSigningIn = _ =>
            {
                signedIn = true;
                return Task.CompletedTask;
            });
        builder.AddCookieSignIn();
        await using var services = builder.Services.BuildServiceProvider();
        var options = services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var properties = new AuthenticationProperties();

        await options.Events.OnSigningIn(new CookieSigningInContext(
            new DefaultHttpContext { RequestServices = services },
            new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler)),
            options,
            new ClaimsPrincipal(),
            properties,
            new CookieOptions()));

        Assert.True(signedIn);
        Assert.True(properties.Items.ContainsKey(SignInSettings.SignedInAtItem));
    }

    [Fact]
    public async Task EventsByTypeAreRefusedSinceTheyWouldSkipTheAgeLimit()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.AddCookieSignIn(options => options.EventsType = typeof(CookieAuthenticationEvents));
        await using var services = builder.Services.BuildServiceProvider();

        var exception = Assert.Throws<InvalidOperationException>(() =>
            services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme));

        Assert.Contains("not options.EventsType", exception.Message, StringComparison.Ordinal);
    }
}
