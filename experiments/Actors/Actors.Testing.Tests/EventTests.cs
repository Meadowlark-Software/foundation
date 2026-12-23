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
        _test.Serve(SpoutMessage.Kind, name => new Spout(name));
        _test.Serve(JarMessage.Kind, (node, _) => new Jar(node, _ => { }));
        _test.Serve(FloorMessage.Kind, _ => new Floor());
        _test.Serve(SweeperMessage.Kind, _ => new Sweeper());
        for (var coins = 1; coins <= 10; coins++)
        {
            _test.Get(SpoutMessage.Kind, $"spout{coins % 3}").Tell(new PourOut(coins));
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
        _test.Serve(FloorMessage.Kind, _ => new Floor());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 2));

        await _test.SettleAsync(Cancellation);

        Assert.Equal(3, await PouredAsync());
    }

    [Fact]
    public async Task AProjectionKnowsWhatAnEventIsAboutAndWhenItWasPublishedWhenItIsWorkedOutAgainToo()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(60));
        await using var test = new ActorTest(time);
        test.Serve(SpoutMessage.Kind, name => new Spout(name));
        test.Serve(GaugeMessage.Kind, _ => new Gauge());
        test.Get(SpoutMessage.Kind, "a").Tell(new PourOut(1));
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
        _test.Serve(SweeperMessage.Kind, _ => new Sweeper());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 2));

        await _test.SettleAsync(Cancellation);

        Assert.Equal(2, (await _test.Get(JarMessage.Kind, new JarId("swept")).CountAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AnEventThatIsNotHandledFailsTheTest()
    {
        _test.Serve(FloorMessage.Kind, _ => new Floor());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 13));

        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.Contains("Thirteen is not counted.", error.InnerExceptions[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProjectionThatComesOutOtherwiseWhenWorkedOutAgainFailsTheTestOnce()
    {
        _test.Serve(FloorMessage.Kind, _ => new Leak());
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));
        _test.Publish(SpoutEvent.Stream, "b", new Poured("b", 1));
        await _test.SettleAsync(Cancellation);
        _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));

        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.Contains("'/floors/a'", error.Message, StringComparison.Ordinal);
        Assert.Contains("""It was {"coins":2}, and is now {"coins":3}.""", Assert.Single(error.InnerExceptions).Message, StringComparison.Ordinal);
        await _test.SettleAsync(Cancellation);
    }

    [Fact]
    public async Task AQuestionAfterAnActorNeedsNoSettling()
    {
        _test.Serve(SpoutMessage.Kind, name => new Spout(name));
        _test.Serve(FloorMessage.Kind, _ => new Floor());
        var spout = _test.Get(SpoutMessage.Kind, "a");
        (await spout.PourOutAsync(3, Cancellation)).Require();

        Assert.Equal(3, (await _test.Get(FloorMessage.Kind, "floor").GetPouredAsync(Cancellation, after: spout)).Require());
    }

    [Fact]
    public async Task AProjectionIsFollowedWhileTheClockStandsStill()
    {
        await using var test = new ActorTest(new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(60)));
        test.Serve(SpoutMessage.Kind, name => new Spout(name));
        test.Serve(FloorMessage.Kind, _ => new Floor());
        await using var poured = test.Get(FloorMessage.Kind, "floor").FollowPoured(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.True(await poured.MoveNextAsync());
        Assert.Equal(0, poured.Current);

        test.Get(SpoutMessage.Kind, "a").Tell(new PourOut(3));

        Assert.True(await poured.MoveNextAsync());
        Assert.Equal(3, poured.Current);

        // One who follows is not something to wait for.
        await test.SettleAsync(Cancellation);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public async Task AProjectionThatThrowsOnlyWhenWorkedOutAgainFailsTheTest(int events, bool fails)
    {
        _test.Serve(FloorMessage.Kind, _ => new Tired());
        for (var each = 0; each < events; each++)
        {
            _test.Publish(SpoutEvent.Stream, "a", new Poured("a", 1));
        }

        var failures = await _test.TakeFailuresAsync(Cancellation);

        Assert.Equal(fails, failures.Any(failure => failure.Error.Message.Contains("Three is too many.", StringComparison.Ordinal)));
        Assert.Equal(fails ? 1 : 0, failures.Count);
    }

    private async Task<int> PouredAsync() => (await _test.Get(FloorMessage.Kind, "floor").GetPouredAsync(Cancellation)).Require();
}
