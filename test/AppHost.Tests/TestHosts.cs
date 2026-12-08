using System.ComponentModel.DataAnnotations;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Web.DependencyInjection;
using Microsoft.AspNetCore.Builder;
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

    /// <summary>A web host with the web defaults and settings of its own, which awaits before it builds, as an async Main may.</summary>
    public static async Task OrdersApiAsync(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.AddWebDefaults();
        builder.AddSettings<OrdersSettings>(Section);
        builder.Services.AddHostedService<RecordingService>();
        await Task.Yield();
        var app = builder.Build();
        await app.RunAsync();
    }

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
