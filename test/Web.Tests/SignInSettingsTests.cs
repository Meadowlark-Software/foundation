using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Builder;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class SignInSettingsTests
{
    [Fact]
    public void AKeyTheSignInSectionDoesNotReadStopsTheStartAndTheOpenIdSectionIsLeftToItsPackage()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SignIn:IdleTimeot"] = "00:30:00",
            ["SignIn:OpenId:Authority"] = "https://id.example",
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddCookieSignIn());

        Assert.Equal(
            "The SignIn settings are wrong, so the host does not start: SignIn:IdleTimeot is not a setting SignInSettings or OpenIdSignInSection reads.",
            exception.Message);
    }

    [Fact]
    public void RegisteringCookieSignInTwiceIsRefused()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.AddCookieSignIn();

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddCookieSignIn());

        Assert.Contains("AddCookieSignIn was called twice", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RegisteringTheWebDefaultsTwiceIsRefused()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.AddWebDefaults();

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddWebDefaults());

        Assert.Contains("AddWebDefaults was called twice", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("00:00:00", "12:00:00", "SignIn:IdleTimeout must be above zero")]
    [InlineData("13:00:00", "12:00:00", "SignIn:MaxAge must be no shorter than SignIn:IdleTimeout")]
    public void AnIdleTimeoutThatIsNotAboveZeroOrIsLongerThanTheAgeLimitStopsTheStart(string idleTimeout, string maxAge, string expected)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SignIn:IdleTimeout"] = idleTimeout,
            ["SignIn:MaxAge"] = maxAge,
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddCookieSignIn());

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATimeoutSetInCodeWinsOverConfigurationAndTheOtherKeepsWhatConfigurationSays()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["SignIn:IdleTimeout"] = "02:00:00",
            ["SignIn:MaxAge"] = "08:00:00",
        });

        builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });
        await using var services = builder.Services.BuildServiceProvider();

        Assert.Equal(new SignInSettings { IdleTimeout = TimeSpan.FromMinutes(20), MaxAge = TimeSpan.FromHours(8) }, services.GetRequiredService<SignInSettings>());
        Assert.Equal(TimeSpan.FromMinutes(20), CookieOptions(services).ExpireTimeSpan);
    }

    [Fact]
    public void ATimeoutSetInCodeIsCheckedWithTheConfiguredOne()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["SignIn:MaxAge"] = "01:00:00" });

        var exception = Assert.Throws<InvalidOperationException>(() =>
            builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromHours(2) }));

        Assert.Contains("SignIn:MaxAge must be no shorter than SignIn:IdleTimeout, 02:00:00; it is 01:00:00", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheCookiesOptionsCanBeSetWithTheSettings()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero));
        builder.Services.AddSingleton<TimeProvider>(time);
        var validated = false;

        builder.AddCookieSignIn(
            signIn => signIn with { MaxAge = TimeSpan.FromHours(4) },
            options => options.Events.OnValidatePrincipal = _ =>
            {
                validated = true;
                return Task.CompletedTask;
            });
        await using var services = builder.Services.BuildServiceProvider();
        var options = CookieOptions(services);
        var properties = new AuthenticationProperties();
        properties.Items[SignInSettings.SignedInAtItem] = time.GetUtcNow().ToString("O", System.Globalization.CultureInfo.InvariantCulture);

        await options.Events.OnValidatePrincipal(new CookieValidatePrincipalContext(
            new DefaultHttpContext { RequestServices = services },
            new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler)),
            options,
            new AuthenticationTicket(new ClaimsPrincipal(), properties, CookieAuthenticationDefaults.AuthenticationScheme)));

        Assert.Equal(TimeSpan.FromHours(4), services.GetRequiredService<SignInSettings>().MaxAge);
        Assert.True(validated);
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

    private static CookieAuthenticationOptions CookieOptions(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
}
