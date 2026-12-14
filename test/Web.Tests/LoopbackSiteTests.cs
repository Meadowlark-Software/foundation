using System.Net;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.Tests;

public sealed partial class LoopbackSiteTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheSiteAnswersOnALoopbackPortOfItsOwnInProductionUnlessTold()
    {
        await using var first = new LoopbackSite(new LoopbackSiteOptions { Pipeline = MapEnvironment });
        await using var second = new LoopbackSite(new LoopbackSiteOptions { Pipeline = MapEnvironment, Environment = "Staging" });
        await first.StartAsync(Token);
        await second.StartAsync(Token);

        Assert.True(IPAddress.IsLoopback(IPAddress.Parse(first.Address.Host)));
        Assert.NotEqual(first.Address.Port, second.Address.Port);
        Assert.Equal("Production", await first.Client.GetStringAsync("/environment", Token));
        Assert.Equal("Staging", await second.Client.GetStringAsync("/environment", Token));
    }

    [Fact]
    public async Task TheServiceRegistersAfterTheSettingsAreInPlace()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Settings = new Dictionary<string, string?> { ["Greeting"] = "hello" },
            Register = builder => builder.Services.AddSingleton(new Greeting(builder.Configuration["Greeting"] ?? "none")),
            Pipeline = app => app.MapGet("/greeting", (Greeting greeting) => greeting.Text),
        });
        await site.StartAsync(Token);

        Assert.Equal("hello", await site.Client.GetStringAsync("/greeting", Token));
        Assert.Equal("hello", site.Services.GetRequiredService<Greeting>().Text);
    }

    [Fact]
    public async Task WhatTheSiteLogsIsKeptWithItsLevelAndCategory()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Pipeline = app => app.MapGet("/order", (ILogger<LoopbackSiteTests> logger) =>
            {
                OrderLog.Placed(logger, 42);
                return Results.NoContent();
            }),
        });
        await site.StartAsync(Token);

        using var response = await site.Client.GetAsync("/order", Token);

        var logged = Assert.Single(site.Logs.GetSnapshot(), record => record.Category == typeof(LoopbackSiteTests).FullName);
        Assert.Equal(LogLevel.Information, logged.Level);
        Assert.Equal("Order 42 placed", logged.Message);
    }

    [Fact]
    public async Task TheClientKeepsNoCookiesSoEachTestCarriesItsOwn()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Pipeline = app =>
            {
                app.MapGet("/set", (HttpContext context) => context.Response.Cookies.Append("flavour", "plain"));
                app.MapGet("/read", (HttpContext context) => context.Request.Headers.Cookie.ToString());
            },
        });
        await site.StartAsync(Token);

        using var set = await site.Client.GetAsync("/set", Token);

        Assert.True(set.Headers.Contains("Set-Cookie"));
        Assert.Equal(string.Empty, await site.Client.GetStringAsync("/read", Token));
    }

    [Fact]
    public async Task StaticFilesComeFromTheGivenWebRoot()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions
        {
            WebRoot = new EmbeddedFileProvider(typeof(LoopbackSiteTests).Assembly, $"{typeof(LoopbackSiteTests).Namespace}.plain"),
            Pipeline = app => app.MapGet("/root", (IWebHostEnvironment environment) =>
                string.Join(",", environment.WebRootFileProvider.GetDirectoryContents(string.Empty).Select(file => file.Name))),
        });
        await site.StartAsync(Token);

        Assert.Equal("index.html", await site.Client.GetStringAsync("/root", Token));
    }

    [Fact]
    public void ASiteInProductionWithAServiceThatCannotBeBuiltFailsWhenItIsBuilt()
    {
        var thrown = Assert.Throws<AggregateException>(() => new LoopbackSite(new LoopbackSiteOptions
        {
            Register = builder => builder.Services.AddSingleton<Welcome>(),
            Pipeline = MapEnvironment,
        }));

        Assert.Contains(thrown.InnerExceptions, inner => inner.Message.Contains(nameof(Greeting), StringComparison.Ordinal));
    }

    [Fact]
    public async Task AScopedServiceResolvedFromTheRootFailsInProduction()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Register = builder => builder.Services.AddScoped(_ => new Greeting("hello")),
            Pipeline = MapEnvironment,
        });

        Assert.Throws<InvalidOperationException>(() => site.Services.GetRequiredService<Greeting>());
    }

    [Fact]
    public async Task ASiteThatSetsItsOwnServiceProviderOptionsKeepsThem()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Register = builder =>
            {
                builder.Host.UseDefaultServiceProvider(provider => provider.ValidateOnBuild = false);
                builder.Services.AddSingleton<Welcome>();
            },
            Pipeline = MapEnvironment,
        });
        await site.StartAsync(Token);

        Assert.Equal("Production", await site.Client.GetStringAsync("/environment", Token));
    }

    [Fact]
    public async Task TheSiteHasNoAddressUntilItStarts()
    {
        await using var site = new LoopbackSite(new LoopbackSiteOptions { Pipeline = MapEnvironment });

        Assert.Throws<InvalidOperationException>(() => site.Address);
    }

    private static void MapEnvironment(WebApplication app) =>
        app.MapGet("/environment", (IHostEnvironment environment) => environment.EnvironmentName);

    private sealed record Greeting(string Text);

    // Only the container reads it, when it checks that Welcome can be built.
    // ReSharper disable once NotAccessedPositionalProperty.Local
    private sealed record Welcome(Greeting Greeting);

    private static partial class OrderLog
    {
        [LoggerMessage(Level = LogLevel.Information, Message = "Order {Number} placed")]
        public static partial void Placed(ILogger logger, int number);
    }
}
