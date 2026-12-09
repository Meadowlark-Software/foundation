using System.ComponentModel.DataAnnotations;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.ServiceDefaults.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.AppHost.Tests;

/// <summary>
/// Entry points written as a service's <c>Program</c> is, for <c>ProjectHost</c> to build: each builds its host from the
/// arguments it is given and runs it, which <c>ProjectHost</c> stops before it happens.
/// </summary>
/// <remarks>Static because entry points are.</remarks>
internal static class TestHosts
{
    public const string Section = "Orders";

    /// <summary>What a deployed API's own settings hold, as its <c>appsettings.json</c> or its app host would give it.</summary>
    private static readonly Dictionary<string, string?> DeployedSettings = new() { ["AllowedHosts"] = "orders.example.com" };

    /// <summary>A web host with the web defaults and settings of its own, which awaits before it builds, as an async Main may.</summary>
    public static async Task OrdersApiAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.AddInMemoryCollection(DeployedSettings);
        builder.AddWebDefaults();
        builder.AddSettings<OrdersSettings>(Section);
        builder.Services.AddHostedService<RecordingService>();
        await Task.Yield();
        var app = builder.Build();
        await app.RunAsync();
    }

    /// <summary>A web host as the repository template's API builds it: the service defaults, with the health server, and the web defaults.</summary>
    public static async Task TemplateApiAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.AddInMemoryCollection(DeployedSettings);
        builder.AddServiceDefaults();
        builder.AddWebDefaults();
        var app = builder.Build();
        await app.RunAsync();
    }

    /// <summary>
    /// A web host that builds only once <paramref name="release"/> completes, long after it was given up on, and
    /// completes <paramref name="aborted"/> when it is stopped as it builds; were it run, its recording service would start.
    /// </summary>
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

    /// <summary>A generic host that keeps what its configuration says, for a test of the keys it is given.</summary>
    public static void ConfigurationJob(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddSingleton(new GivenConfiguration(builder.Configuration.AsEnumerable().ToDictionary(StringComparer.OrdinalIgnoreCase)));
        builder.Build().Run();
    }

    public sealed record GivenConfiguration(IReadOnlyDictionary<string, string?> Values);

    /// <summary>A generic host, as a migration job is, with settings checked only as the host starts.</summary>
    public static void OrdersJob(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddOptions<OrdersSettings>().BindConfiguration(Section).ValidateDataAnnotations().ValidateOnStart();
        builder.Build().Run();
    }

    /// <summary>An entry point that fails before it builds a host.</summary>
    public static void Failing(string[] args) => throw new InvalidOperationException(FailureMessage);

    /// <summary>An entry point that returns without building a host.</summary>
    public static void Empty(string[] args)
    {
    }

    public const string FailureMessage = "The orders host could not start.";

    public sealed record OrdersSettings
    {
        [Range(1, 100)]
        public int Limit { get; init; } = 1;
    }

    /// <summary>Records whether the host was run, which it must not be.</summary>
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
