using System.Runtime.CompilerServices;
using Meadowlark.Foundation.Actors.Testing;
using Meadowlark.Foundation.Web.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Web.Tests;

public sealed class LiveUpdatesTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly TaskCompletionSource _breaking = new();
    private readonly ActorTest _actors = new();
    private readonly LoopbackSite _site;

    public LiveUpdatesTests()
    {
        _actors.Serve(VisitsMessage.Kind, _ => new Visits());
        _site = new LoopbackSite(new LoopbackSiteOptions
        {
            Register = builder => builder.Services.AddSingleton<TimeProvider>(_time),
            Pipeline = app =>
            {
                app.MapGet("/live", () => new LiveUpdates().Add("a", _actors.Get(VisitsMessage.Kind, "a").FollowVisits).Add("b", _actors.Get(VisitsMessage.Kind, "b").FollowVisits));
                app.MapGet("/breaks", () => new LiveUpdates().Add("a", BreakAsync));
            },
        });
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _site.DisposeAsync();
        await _actors.DisposeAsync();
    }

    [Fact]
    public async Task APageIsSentWhatThereIsAndWhatChangesUntilTheAppStops()
    {
        using var page = await OpenAsync("/live");
        Assert.Equal(["a: 0", "b: 0"], new[] { await NextAsync(page), await NextAsync(page) }.Order(StringComparer.Ordinal));

        (await _actors.Get(VisitsMessage.Kind, "b").VisitAsync(isBad: false, Cancellation)).Require();
        Assert.Equal("b: 1", await NextAsync(page));

        _site.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();
        Assert.Null(await NextAsync(page));
    }

    [Fact]
    public async Task SomethingIsSentNowAndThen()
    {
        using var page = await OpenAsync("/live");
        await NextAsync(page);
        await NextAsync(page);

        _time.Advance(TimeSpan.FromSeconds(25));

        Assert.Equal("still-here: ", await NextAsync(page));
    }

    [Fact]
    public async Task AConnectionEndsIfWhatItFollowsFailsSoThatThePageConnectsAgain()
    {
        using var page = await OpenAsync("/breaks");
        Assert.Equal("a: 1", await NextAsync(page));

        _breaking.SetResult();

        Assert.Null(await NextAsync(page));
        Assert.Contains(_site.Logs.GetSnapshot(), each => each.Exception?.Message == "Broken.");
    }

    // Skips the line that says when to connect again.
    private static async Task<string?> NextAsync(StreamReader page)
    {
        string? name = null;
        while (await page.ReadLineAsync(Cancellation).AsTask().WaitAsync(TimeSpan.FromSeconds(20), Cancellation) is { } line)
        {
            if (line.StartsWith("event: ", StringComparison.Ordinal))
            {
                name = line[7..];
            }
            else if (line.StartsWith("data: ", StringComparison.Ordinal))
            {
                return $"{name}: {line[6..]}";
            }
        }

        return null;
    }

    private async Task<StreamReader> OpenAsync(string path)
    {
        await _site.StartAsync(Cancellation);
        return new StreamReader(await _site.Client.GetStreamAsync(path, Cancellation));
    }

    private async IAsyncEnumerable<int> BreakAsync([EnumeratorCancellation] CancellationToken stopping)
    {
        yield return 1;
        await _breaking.Task.WaitAsync(stopping);
        throw new InvalidOperationException("Broken.");
    }
}
