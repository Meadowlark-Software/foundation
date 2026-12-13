using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Web.SignIn.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.SignIn.Tests;

public sealed class OpenIdSignInSettingsTests
{
    private const string Provider = "https://id.example/tenant";
    private const string ClientId = "orders-client";
    private const string FakeClientSecret = "not-a-real-secret";

    [Theory]
    [InlineData("http://id.example", "Production", "the provider's absolute HTTPS address")]
    [InlineData("id.example", "Development", "the provider's absolute HTTPS address, or HTTP in development")]
    public void AProviderAddressThatIsNotAbsoluteHttpsStopsTheStart(string authority, string environment, string expected)
    {
        var builder = Builder(environment, new Dictionary<string, string?> { ["SignIn:OpenId:Authority"] = authority, ["SignIn:OpenId:ClientId"] = ClientId });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddOpenIdSignIn());

        Assert.Contains($"SignIn:OpenId:Authority must be {expected}; it is '{authority}'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AProviderWithNoClientIdStopsTheStart()
    {
        var builder = Builder("Production", new Dictionary<string, string?> { ["SignIn:OpenId:Authority"] = Provider });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddOpenIdSignIn());

        Assert.Contains("SignIn:OpenId:ClientId must be the client ID", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AKeyTheOpenIdSectionDoesNotReadStopsTheStart()
    {
        var builder = Builder("Production", new Dictionary<string, string?>
        {
            ["SignIn:OpenId:Authority"] = Provider,
            ["SignIn:OpenId:ClientId"] = ClientId,
            ["SignIn:OpenId:ClientSecrett"] = "secret",
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddOpenIdSignIn());

        Assert.Contains("SignIn:OpenId:ClientSecrett is not a setting OpenIdSignInSettings reads", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuildThatWritesTheApiDocumentStartsWithNoProvider()
    {
        var check = new SettingsCheck(OpenIdSignInSettings.SectionName);

        new OpenIdSignInSettings().Check(check, development: false, documentBuild: true);

        Assert.Empty(check.Problems);
    }

    [Fact]
    public async Task SettingsSetInCodeWinOverConfigurationAndReachTheProvidersOptions()
    {
        var builder = Builder("Production", new Dictionary<string, string?>
        {
            ["SignIn:OpenId:Authority"] = "https://other.example",
            ["SignIn:OpenId:ClientId"] = ClientId,
            ["SignIn:OpenId:ClientSecret"] = FakeClientSecret,
        });

        builder.AddOpenIdSignIn(openId => openId with { Authority = new Uri(Provider), NameClaim = "email" });
        await using var services = builder.Services.BuildServiceProvider();

        var options = services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
        Assert.Equal(Provider, options.Authority);
        Assert.Equal(ClientId, options.ClientId);
        Assert.Equal(FakeClientSecret, options.ClientSecret);
        Assert.Equal(["openid", "profile"], options.Scope);
        Assert.False(options.SaveTokens);
        Assert.Equal("email", services.GetRequiredService<OpenIdSignIn>().Settings.NameClaim);
    }

    [Fact]
    public async Task TheProviderSendsThePersonBackToSignInOidcUnlessTheSectionSaysAnotherPath()
    {
        var provider = new Dictionary<string, string?> { ["SignIn:OpenId:Authority"] = Provider, ["SignIn:OpenId:ClientId"] = ClientId };
        var unset = Builder("Production", provider);
        var set = Builder("Production", new Dictionary<string, string?>(provider) { ["SignIn:OpenId:CallbackPath"] = "/api/auth/callback" });

        unset.AddOpenIdSignIn();
        set.AddOpenIdSignIn();
        await using var unsetServices = unset.Services.BuildServiceProvider();
        await using var setServices = set.Services.BuildServiceProvider();

        Assert.Equal("/signin-oidc", CallbackPathOf(unsetServices));
        Assert.Equal("/api/auth/callback", CallbackPathOf(setServices));
    }

    [Theory]
    [InlineData("auth/callback")]
    [InlineData("/")]
    [InlineData("/callback?from=provider")]
    public void ACallbackPathThatIsNotAPathOnThisSiteStopsTheStart(string path)
    {
        var builder = Builder("Production", new Dictionary<string, string?>
        {
            ["SignIn:OpenId:Authority"] = Provider,
            ["SignIn:OpenId:ClientId"] = ClientId,
            ["SignIn:OpenId:CallbackPath"] = path,
        });

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddOpenIdSignIn());

        Assert.Contains($"SignIn:OpenId:CallbackPath must be a path on this site, such as /signin-oidc; it is '{path}'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSecretIsLeftOutWhenTheSettingsArePrinted()
    {
        var printed = new OpenIdSignInSettings { Authority = new Uri(Provider), ClientId = ClientId, ClientSecret = FakeClientSecret }.ToString();

        Assert.DoesNotContain(FakeClientSecret, printed, StringComparison.Ordinal);
        Assert.Contains("ClientSecret = set", printed, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceEventsTypeIsRefusedAsItWouldSkipThePackagesEvents()
    {
        var builder = Builder("Production", new Dictionary<string, string?> { ["SignIn:OpenId:Authority"] = Provider, ["SignIn:OpenId:ClientId"] = ClientId });
        builder.AddOpenIdSignIn(openId => openId, options => options.EventsType = typeof(OpenIdConnectEvents));
        using var services = builder.Services.BuildServiceProvider();

        var exception = Assert.Throws<InvalidOperationException>(
            () => services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme));

        Assert.Contains("not options.EventsType", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SigningInThroughAProviderTwiceIsRefused()
    {
        var builder = Builder("Development", new Dictionary<string, string?>());
        builder.AddOpenIdSignIn();

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddOpenIdSignIn());

        Assert.Contains("called twice", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSessionsOwnSettingsAreKeptWhenSetFirst()
    {
        var builder = Builder("Development", new Dictionary<string, string?>());
        builder.AddCookieSignIn(signIn => signIn with { IdleTimeout = TimeSpan.FromMinutes(20) });

        builder.AddOpenIdSignIn();
        await using var services = builder.Services.BuildServiceProvider();

        Assert.Equal(TimeSpan.FromMinutes(20), Assert.Single(services.GetServices<SignInSettings>()).IdleTimeout);
    }

    private static string? CallbackPathOf(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme).CallbackPath.Value;

    private static WebApplicationBuilder Builder(string environment, Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddLogging();
        return builder;
    }
}
