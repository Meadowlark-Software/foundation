using System.Net;
using Meadowlark.Foundation.Platform;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Actors.Web.Tests;

/// <summary>An app that runs its actors on a real server.</summary>
public sealed class NatsActorsAppTests : IAsyncDisposable
{
    private readonly NatsServer _server;

    // Its own per test, as tests share the server.
    private readonly string _application = $"t{Guid.NewGuid():N}";
    private readonly List<LoopbackSite> _sites = [];

    public NatsActorsAppTests(NatsServer server)
    {
        _server = server;
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var site in _sites)
        {
            await site.DisposeAsync();
        }
    }

    [Fact]
    public async Task ANewVersionTakesOverWhileTheOldOneStillAnswers()
    {
        var old = Site(name: "old", build: "1");
        await old.StartAsync(Cancellation);
        await VisitAsync(old);

        var next = Site(name: "new", build: "2");
        await next.StartAsync(Cancellation);
        await VisitAsync(old);
        await VisitAsync(next);
        await old.DisposeAsync();
        await VisitAsync(next);

        Assert.Equal("4", await next.Client.GetStringAsync("/visits", Cancellation));
    }

    [Fact]
    public async Task TwoOfOneNameDoNotRunTogether()
    {
        await Site().StartAsync(Cancellation);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Site().StartAsync(Cancellation));

        // The name of the computer, if the app gives none.
        Assert.Contains($"'{new ProcessEnvironment().MachineName.Replace('.', '-').Replace('_', '-')}' is already running", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhatAnActorThrowsIsLogged()
    {
        var site = Site();
        await site.StartAsync(Cancellation);

        using var answer = await site.Client.PostAsync("/visits?isBad=true", null, Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, answer.StatusCode);
        Assert.Contains(site.Logs.GetSnapshot(), each => each.Message == "/visits/a failed." && each.Exception?.Message == "Bad visit.");
    }

    [Fact]
    public void AWrongSettingOrASecondCallIsRefusedAsTheAppIsBuilt()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration["Nats:MostBytes"] = "0";
        builder.Configuration["Nats:Uri"] = "nats://localhost";
        var error = Assert.Throws<InvalidOperationException>(() => builder.AddNatsActors(_application, Serve));
        Assert.Contains("Nats:MostBytes must be at least 1", error.Message, StringComparison.Ordinal);
        Assert.Contains("Nats:Uri is not a setting", error.Message, StringComparison.Ordinal);

        var other = WebApplication.CreateSlimBuilder();
        other.AddNatsActors(_application, Serve);
        Assert.Throws<InvalidOperationException>(() => other.AddNatsActors(_application, Serve));
    }

    [Fact]
    public async Task AnActorIsGivenTheAppsServicesAndCanReachTheOthers()
    {
        IActors? given = null;
        var site = Site(serve: (actors, services) =>
        {
            given = services.GetRequiredService<IActors>();
            Serve(actors);
        });

        await site.StartAsync(Cancellation);

        Assert.Same(site.Services.GetRequiredService<IActors>(), given);
    }

    private static void Serve(IActorHost actors) => actors.Serve(VisitsMessage.Kind, _ => new Visits());

    private static async Task VisitAsync(LoopbackSite site)
    {
        using var answer = await site.Client.PostAsync("/visits", null, Cancellation);
        Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
    }

    private LoopbackSite Site(string? name = null, string? build = null, Action<IActorHost, IServiceProvider>? serve = null)
    {
        var site = new LoopbackSite(new LoopbackSiteOptions
        {
            Settings = new Dictionary<string, string?> { ["Nats:Url"] = _server.Url },
            Register = builder => builder.AddNatsActors(
                _application, serve ?? ((actors, _) => Serve(actors)), options => options with { Name = name ?? options.Name, Build = build }),
            Pipeline = app =>
            {
                var visits = app.Services.GetRequiredService<IActors>().Get(VisitsMessage.Kind, "a");
                app.MapPost("/visits", async (bool? isBad, CancellationToken stopping) => Results.StatusCode(
                    await visits.VisitAsync(isBad ?? false, stopping) is DeliveryOutcome.Handled ? StatusCodes.Status204NoContent : StatusCodes.Status503ServiceUnavailable));
                app.MapGet("/visits", async (CancellationToken stopping) => (await visits.GetVisitsAsync(stopping)).Require());
            },
        });
        _sites.Add(site);
        return site;
    }
}
