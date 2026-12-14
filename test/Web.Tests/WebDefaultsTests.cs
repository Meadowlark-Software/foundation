using System.Net;
using System.Threading.RateLimiting;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class WebDefaultsTests
{
    private const string Things = "/api/things";
    private const string Costly = "/api/costly";
    private const string ConfiguredPermits = "100";
    private const int PermitsSetInCode = 1;
    private const string ConfiguredCostlyPermits = "7";
    private const string ListedProxy = "10.0.4.17";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AValueSetInCodeWinsOverConfigurationAndTheOthersKeepWhatConfigurationSays()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimits:PermitsPerMinute"] = ConfiguredPermits,
            ["RateLimits:CostlyPermitsPerMinute"] = ConfiguredCostlyPermits,
            ["Hsts:IncludeSubDomains"] = "true",
        });

        builder.AddWebDefaults(web => web with
        {
            RateLimits = web.RateLimits with { PermitsPerMinute = PermitsSetInCode },
            ForwardedHeaders = web.ForwardedHeaders with { KnownProxies = [ListedProxy], ForwardLimit = 2 },
        });
        await using var services = builder.Services.BuildServiceProvider();

        var rateLimits = services.GetRequiredService<RateLimitSettings>();
        Assert.Equal(PermitsSetInCode, rateLimits.PermitsPerMinute);
        Assert.Equal(int.Parse(ConfiguredCostlyPermits, System.Globalization.CultureInfo.InvariantCulture), rateLimits.CostlyPermitsPerMinute);
        Assert.True(services.GetRequiredService<IOptions<HstsOptions>>().Value.IncludeSubDomains);
        var forwarded = services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
        Assert.Equal(2, forwarded.ForwardLimit);
        Assert.Contains(IPAddress.Parse(ListedProxy), forwarded.KnownProxies);
    }

    [Fact]
    public async Task ALimitSetInCodeIsTheOneRequestsMeet()
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseRateLimits();
                app.MapGet(Things, () => TypedResults.NoContent());
            },
            settings: new Dictionary<string, string?> { ["RateLimits:PermitsPerMinute"] = ConfiguredPermits },
            defaults: web => web with { RateLimits = web.RateLimits with { PermitsPerMinute = PermitsSetInCode } });
        await site.StartAsync(Token);

        using var allowed = await site.Client.GetAsync(Things, Token);
        using var refused = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    [Fact]
    public void AnInvalidValueSetInCodeStopsTheStartAsOneInConfigurationDoes()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["ForwardedHeaders:ForwardLimit"] = "2" });

        var error = Assert.Throws<InvalidOperationException>(() =>
            builder.AddWebDefaults(web => web with { ForwardedHeaders = web.ForwardedHeaders with { ForwardLimit = 0 } }));

        Assert.Contains("ForwardedHeaders:ForwardLimit must be the number of proxies in front of the API, at least 1; it is 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CodeThatCorrectsAnInvalidConfiguredValueLetsItStart()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimits:RequestsAtOnce"] = "0" });

        var error = Record.Exception(() => builder.AddWebDefaults(web => web with { RateLimits = web.RateLimits with { RequestsAtOnce = 4 } }));

        Assert.Null(error);
    }

    // Factor kept its own limits in the RateLimits section, under keys the package ignored, and its own limiter
    // replaced the package's only because it was registered after it.
    [Theory]
    [InlineData("RateLimits:Everything:Burst", "RateLimits:Everything is not a setting")]
    [InlineData("Hsts:MaxAge", "Hsts:MaxAge is not a setting")]
    [InlineData("ForwardedHeaders:KnownProxy:0", "ForwardedHeaders:KnownProxy is not a setting")]
    public void AKeyThePackageDoesNotReadStopsTheStartNamingIt(string key, string expected)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = "1" });

        var error = Assert.Throws<InvalidOperationException>(() => builder.AddWebDefaults());

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MistakesInSeveralSectionsAreNamedAtOnce()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ForwardedHeaders:KnownProxies:0"] = "not-an-address",
            ["Cors:AllowedOrigins:0"] = "https://shop.example/",
            ["RateLimits:RequestsAtOnce"] = "0",
            ["RateLimits:RequestsWaiting"] = "-1",
        });

        var error = Assert.Throws<InvalidOperationException>(() => builder.AddWebDefaults());

        Assert.StartsWith("The ForwardedHeaders, Cors and RateLimits settings are wrong, so the host does not start: ", error.Message, StringComparison.Ordinal);
        Assert.Contains("ForwardedHeaders:KnownProxies:0 must be an IP address; it is 'not-an-address'", error.Message, StringComparison.Ordinal);
        Assert.Contains("Cors:AllowedOrigins:0 must be an origin as a browser sends it", error.Message, StringComparison.Ordinal);
        Assert.Contains("RateLimits:RequestsAtOnce must be at least 1; it is 0", error.Message, StringComparison.Ordinal);
        Assert.Contains("RateLimits:RequestsWaiting must be at least 0; it is -1", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASettingSpelledInAnotherCaseIsKnown()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimits:permitsperminute"] = ConfiguredPermits });

        var error = Record.Exception(() => builder.AddWebDefaults());

        Assert.Null(error);
    }

    [Fact]
    public async Task OwnRateLimitsWinOverThePackagesAndMayKeepTheirSettingsInItsSection()
    {
        await using var site = WebSite.Create(
            app =>
            {
                app.UseRateLimits();
                app.MapGet(Things, () => TypedResults.NoContent());
                app.MapGet(Costly, () => TypedResults.NoContent()).RequireRateLimiting(RateLimits.Costly);
            },
            settings: new Dictionary<string, string?>
            {
                ["RateLimits:PermitsPerMinute"] = ConfiguredPermits,
                ["RateLimits:Everything:PerMinute"] = "2",
            },
            defaults: web => web with
            {
                OwnRateLimits = options => options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(_ =>
                    RateLimitPartition.GetFixedWindowLimiter("everyone", _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 2,
                        Window = TimeSpan.FromMinutes(1),
                    })),
            });
        await site.StartAsync(Token);

        using var allowed = await site.Client.GetAsync(Things, Token);
        using var costly = await site.Client.GetAsync(Costly, Token);
        using var refused = await site.Client.GetAsync(Things, Token);

        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, costly.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
    }

    // Factor's own limits sit beside the package's in the RateLimits section; naming their type keeps a misspelling of
    // either from being ignored.
    [Theory]
    [InlineData("RateLimits:Everything:Burst", null)]
    [InlineData("RateLimits:PermitsPerMinute", null)]
    [InlineData("RateLimits:Everythng:Burst", "RateLimits:Everythng is not a setting RateLimitSettings or OwnLimits reads")]
    public void OwnRateLimitSettingsAreKnownBesideThePackagesAndAnyOtherKeyStopsTheStart(string key, string? expected)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = "1" });

        var error = Record.Exception(() => builder.AddWebDefaults(web => web with
        {
            OwnRateLimits = _ => { },
            OwnRateLimitSettings = typeof(OwnLimits),
        }));

        if (expected is null)
        {
            Assert.Null(error);
        }
        else
        {
            Assert.Contains(expected, Assert.IsType<InvalidOperationException>(error).Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TrustingAnyProxyInCodeLetsAspNetReadTheHeadersWithNoProxyListed()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["FORWARDEDHEADERS_ENABLED"] = "true" });

        var error = Record.Exception(() => builder.AddWebDefaults(web => web with { ForwardedHeaders = web.ForwardedHeaders with { TrustAnyProxy = true } }));

        Assert.Null(error);
    }

    private sealed record OwnLimits
    {
        // Only the settings check reads it, by reflection.
        // ReSharper disable once UnusedMember.Local
        public Dictionary<string, int> Everything { get; init; } = [];
    }
}
