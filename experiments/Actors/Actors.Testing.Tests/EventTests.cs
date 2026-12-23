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

    private async Task<int> PouredAsync() => (await _test.Get(FloorMessage.Kind, "floor").GetPouredAsync(Cancellation)).Require();
}
