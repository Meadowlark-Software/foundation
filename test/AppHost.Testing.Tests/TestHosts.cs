using System.ComponentModel.DataAnnotations;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.AppHost.Testing.Tests;

// Entry points written like a service's Program. ProjectHost stops each before its host runs.
// Static because entry points are.
internal static class TestHosts
{
    public const string Section = "Orders";

    private static readonly Dictionary<string, string?> DeployedSettings = new() { ["AllowedHosts"] = "orders.example.com" };

    public static async Task OrdersApiAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.AddInMemoryCollection(DeployedSettings);
        builder.AddWebDefaults();
        builder.AddSettings<OrdersSettings>(Section);
        builder.Services.AddHostedService<RecordingService>();
        // Awaits before it builds, as an async Main may.
        await Task.Yield();
        var app = builder.Build();
        await app.RunAsync();
    }

    public static async Task TemplateApiAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.AddInMemoryCollection(DeployedSettings);
        builder.AddServiceDefaults();
        builder.AddWebDefaults();
        var app = builder.Build();
        await app.RunAsync();
    }

    // Builds its host only after ProjectHost has timed out. If the host ran, its recording service would start.
    public static async Task LateApiAsync(string[] args, Task release, TaskCompletionSource aborted)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddHostedService<RecordingService>();
        await release;
        try
        {
            var app = builder.Build();
            await app.RunAsync();
        }
        catch (HostAbortedException)
        {
            aborted.SetResult();
            throw;
        }
    }

    public static void ConfigurationJob(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddSingleton(new GivenConfiguration(builder.Configuration.AsEnumerable().ToDictionary(StringComparer.OrdinalIgnoreCase)));
        builder.Build().Run();
    }

    public sealed record GivenConfiguration(IReadOnlyDictionary<string, string?> Values);

    // Built like a migration job.
    public static void OrdersJob(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddOptions<OrdersSettings>().BindConfiguration(Section).ValidateDataAnnotations().ValidateOnStart();
        builder.Build().Run();
    }

    public static void IncompleteJob(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        AddIncomplete(builder.Services);
        builder.Build().Run();
    }

    public static async Task IncompleteApiAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        AddIncomplete(builder.Services);
        var app = builder.Build();
        await app.RunAsync();
    }

    public static void UnmadeJob(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddSingleton<Makings>().AddScoped<CountedBasket>();
        builder.Build().Run();
    }

    private static void AddIncomplete(IServiceCollection services) =>
        services.AddSingleton<Quotes>().AddScoped<Basket>().AddSingleton<BasketCount>();

    // Never registered.
    public interface IPrices;

    public sealed class Quotes
    {
        public Quotes(IPrices prices) => Prices = prices;

        public IPrices Prices { get; }
    }

    public sealed class Basket;

    // A singleton, so every request would share the first request's basket.
    public sealed class BasketCount
    {
        public BasketCount(Basket basket) => Basket = basket;

        public Basket Basket { get; }
    }

    public sealed class Makings
    {
        public int Count { get; set; }
    }

    public sealed class CountedBasket
    {
        public CountedBasket(Makings makings) => makings.Count++;
    }

    public static void Failing(string[] args) => throw new InvalidOperationException(FailureMessage);

    public static void Empty(string[] args)
    {
    }

    public const string FailureMessage = "The orders host could not start.";

    public sealed record OrdersSettings
    {
        [Range(1, 100)]
        public int Limit { get; init; } = 1;
    }

    // The host must never be run.
    public sealed class RecordingService : IHostedService
    {
        public static int Started;

        public Task StartAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Started);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
