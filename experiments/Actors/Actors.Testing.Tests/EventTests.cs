using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed class EventTests : IAsyncDisposable
{
    private readonly ActorTest _test = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _test.DisposeAsync();

    [Fact]
    public async Task WhatIsPublishedReachesAProjectionAndAReactionOnceBeforeItIsSettled()
    {
        _test.Serve(SpoutMessage.Kind, (_, name) => new Spout(name));
        _test.Serve(JarMessage.Kind, (node, _) => new Jar(node, _ => { }));
        _test.Serve(FloorMessage.Kind, SpoutEvent.Stream, (_, _) => new Floor());
        _test.Serve(SweeperMessage.Kind, SpoutEvent.Stream, (node, _) => new Sweeper(node));
        for (var coins = 1; coins <= 10; coins++)
        {
            _test.Get(SpoutMessage.Kind, $"spout{coins % 3}").PourOut(coins);
        }

        await _test.SettleAsync(Cancellation);

        Assert.Equal(55, await PouredAsync());
        Assert.Equal(55, (await _test.Get(JarMessage.Kind, new JarId("swept")).CountAsync(Cancellation)).Require());
        Assert.Equal(55, _test.Published(SpoutEvent.Stream).Sum(given => given switch { Poured poured => poured.Coins }));
    }

    [Fact]
    public async Task AProjectionIsTestedAloneWithEventsFromBeforeAndAfter()
    {
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));
        _test.Serve(FloorMessage.Kind, SpoutEvent.Stream, (_, _) => new Floor());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 2));

        await _test.SettleAsync(Cancellation);

        Assert.Equal(3, await PouredAsync());
    }

    [Fact]
    public async Task AProjectionKnowsWhatAnEventIsAboutAndWhenItWasPublishedWhenItIsWorkedOutAgainToo()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(60));
        await using var test = new ActorTest(time);
        test.Serve(SpoutMessage.Kind, (_, name) => new Spout(name));
        test.Serve(GaugeMessage.Kind, SpoutEvent.Stream, (_, _) => new Gauge());
        test.Get(SpoutMessage.Kind, "a").PourOut(1);
        await test.SettleAsync(Cancellation);
        time.Advance(TimeSpan.FromHours(1));
        test.Publish(SpoutEvent.Stream, "a", new Poured("other", 1));

        await test.SettleAsync(Cancellation);

        Assert.Equal(new GaugeState(DateTimeOffset.UnixEpoch.AddYears(60).AddHours(1), 2), (await test.Get(GaugeMessage.Kind, "a").GetGaugeAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AReactionIsNotGivenWhatWasBefore()
    {
        _test.Serve(JarMessage.Kind, (node, _) => new Jar(node, _ => { }));
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));
        _test.Serve(SweeperMessage.Kind, SpoutEvent.Stream, (node, _) => new Sweeper(node));
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 2));

        await _test.SettleAsync(Cancellation);

        Assert.Equal(2, (await _test.Get(JarMessage.Kind, new JarId("swept")).CountAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AnEventThatIsNotHandledFailsTheTest()
    {
        _test.Serve(FloorMessage.Kind, SpoutEvent.Stream, (_, _) => new Floor());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 13));

        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.Contains("Thirteen is not counted.", error.InnerExceptions[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProjectionThatComesOutOtherwiseWhenWorkedOutAgainFailsTheTestOnce()
    {
        _test.Serve(FloorMessage.Kind, SpoutEvent.Stream, (_, _) => new Leak());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));
        _test.Publish(SpoutEvent.Stream, "b", new Poured("b", 1));
        await _test.SettleAsync(Cancellation);
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));

        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.Contains("'/floors/a'", error.Message, StringComparison.Ordinal);
        Assert.Contains("""It was {"coins":2}, and is now {"coins":3}.""", Assert.Single(error.InnerExceptions).Message, StringComparison.Ordinal);
        await _test.SettleAsync(Cancellation);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public async Task AProjectionThatThrowsOnlyWhenWorkedOutAgainFailsTheTest(int events, bool fails)
    {
        _test.Serve(FloorMessage.Kind, SpoutEvent.Stream, (_, _) => new Tired());
        for (var each = 0; each < events; each++)
        {
            _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));
        }

        var failures = await _test.TakeFailuresAsync(Cancellation);

        Assert.Equal(fails, failures.Any(failure => failure.Error.Message.Contains("Three is too many.", StringComparison.Ordinal)));
        Assert.Equal(fails ? 1 : 0, failures.Count);
    }

    [Fact]
    public async Task AProjectionToldWhatWasNeverPublishedFailsTheTest()
    {
        _test.Serve(FloorMessage.Kind, SpoutEvent.Stream, (_, _) => new Floor());
        _test.Get(FloorMessage.Kind, "floor").Tell(new SpoutEvent(new Poured("a", 4)));

        // Told, so nothing waits for it, but asking comes after it.
        Assert.Equal(4, await PouredAsync());
        var failure = Assert.Single(await _test.TakeFailuresAsync(Cancellation));

        Assert.Contains("is now never given an event", failure.Error.Message, StringComparison.Ordinal);
    }

    private async Task<int> PouredAsync() => (await _test.Get(FloorMessage.Kind, "floor").GetPouredAsync(Cancellation)).Require();
}
