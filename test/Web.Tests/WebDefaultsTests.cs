using System.Net;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Tests;

public sealed class WebDefaultsTests
{
    private const string Things = "/api/things";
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

        Assert.Contains("ForwardedHeaders:ForwardLimit is 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CodeThatCorrectsAnInvalidConfiguredValueLetsItStart()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimits:RequestsAtOnce"] = "0" });

        var error = Record.Exception(() => builder.AddWebDefaults(web => web with { RateLimits = web.RateLimits with { RequestsAtOnce = 4 } }));

        Assert.Null(error);
    }

    [Fact]
    public void TrustingAnyProxyInCodeLetsAspNetReadTheHeadersWithNoProxyListed()
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["FORWARDEDHEADERS_ENABLED"] = "true" });

        var error = Record.Exception(() => builder.AddWebDefaults(web => web with { ForwardedHeaders = web.ForwardedHeaders with { TrustAnyProxy = true } }));

        Assert.Null(error);
    }
}
