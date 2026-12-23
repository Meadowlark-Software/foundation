using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed class ActorTestTests : IAsyncDisposable
{
    private readonly ActorTest _test = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _test.DisposeAsync();

    [Fact]
    public async Task AnActorThatIsRightPassesAnOrdinaryTest()
    {
        Serve();
        var first = Get("a");
        first.Tell(new Put(100));
        for (var coins = 1; coins <= 10; coins++)
        {
            first.Tell(new Pour(new JarId("b"), coins));
        }

        await _test.SettleAsync(Cancellation);

        Assert.Equal(45, await CountAsync("a"));
        Assert.Equal(55, await CountAsync("b"));
        Assert.Equal(55, (await first.CountOfAsync(new JarId("b"), Cancellation)).Require());
    }

    [Fact]
    public async Task WhatAnActorKeepsOutsideItsStateIsGoneByTheNextMessage()
    {
        _test.Serve(JarMessage.Kind, _ => new HidingJar());

        Get("a").Tell(new Put(5));

        Assert.Equal(0, await CountAsync("a"));
    }

    [Fact]
    public async Task ADurableMessageIsHandledTwiceByAnActorThatKeepsNoState()
    {
        _test.Serve(JarMessage.Kind, (node, key) => key.Name == "loose" ? (IActorRole<JarMessage>)new LooseJar() : new Jar(node, _ => { }));

        Get("a").Tell(new Pour(new JarId("loose"), 5));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(10, await CountAsync("loose"));
    }

    [Fact]
    public async Task WhatAHandlerDoesOutsideItsStateHappensAgainForADurableMessage()
    {
        var charged = 0;
        Serve(_ => Interlocked.Increment(ref charged));

        Get("a").Tell(new Pour(new JarId("b"), 5));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(2, charged);
        Assert.Equal(5, await CountAsync("b"));
    }

    [Fact]
    public async Task ACommandIsRepeatedLikeAnyDurableMessage()
    {
        var handled = 0;
        Serve(_ => Interlocked.Increment(ref handled));

        Assert.IsType<DeliveryOutcome.Handled>(await Get("a").DeliverAsync(new Put(5), null, new CommandId("orders", 1), Cancellation));

        Assert.Equal(2, handled);
        Assert.Equal(5, await CountAsync("a"));
    }

    [Fact]
    public async Task AReminderIsSettledOnceItIsDueAndIsRepeatedLikeADurableMessage()
    {
        var time = new FakeTimeProvider(DateTimeOffset.UnixEpoch.AddYears(60));
        await using var test = new ActorTest(time);
        var handled = 0;
        test.Serve(PledgeMessage.Kind, _ => new Pledge(() => Interlocked.Increment(ref handled)));
        var pledge = test.Get(PledgeMessage.Kind, "a");
        pledge.Tell(new Promise(5));
        pledge.Tell(new Promise(7));
        pledge.Tell(new Promise(-7));
        await test.SettleAsync(Cancellation);
        Assert.Equal(0, handled);

        time.Advance(TimeSpan.FromHours(2));
        await test.SettleAsync(Cancellation);

        Assert.Equal(2, handled);
        Assert.Equal(5, (await pledge.GetPaidAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AMessageThatIsOnlyToldArrivesOnce()
    {
        var handled = 0;
        Serve(_ => Interlocked.Increment(ref handled));

        Get("a").Tell(new Put(5));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(1, handled);
    }

    [Fact]
    public async Task AnActorIsNotStartedAgainUnderItsWork()
    {
        var arrived = new TaskCompletionSource<int>();
        Serve(arrived.SetResult);

        Get("a").Tell(new PutLater(5));

        Assert.Equal(0, await CountAsync("a"));
        Assert.Equal(5, await arrived.Task.WaitAsync(Cancellation));
        Assert.Equal(5, await CountAsync("a"));
    }

    [Fact]
    public async Task ASaveThatFailsUndoesTheHandlerAndWhatItSent()
    {
        Serve();
        Get("a").Tell(new Put(10));
        await _test.SettleAsync(Cancellation);
        _test.FailNextSave(JarMessage.Kind, new JarId("a"));

        Assert.IsType<DeliveryOutcome.Failed>(await Get("a").DeliverAsync(new Pour(new JarId("b"), 4), null, null, Cancellation));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(10, await CountAsync("a"));
        Assert.Equal(0, await CountAsync("b"));
    }

    [Fact]
    public async Task AnActorStartsAgainAfterAReplyToo()
    {
        var made = 0;
        Serve();
        _test.Serve(CupMessage.Kind, _ =>
        {
            Interlocked.Increment(ref made);
            return new Cup(() => { });
        });

        _test.Get(CupMessage.Kind, "cup").Tell(new Draw(new JarId("a"), 1));
        await _test.SettleAsync(Cancellation);

        // At first, after what it was told, and after each of the three times it is given the reply. It is made again only
        // once the last is known to be handled, which is all that the test kit waits for.
        for (var waited = 0; Volatile.Read(ref made) < 5 && waited < 2000; waited++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }

        Assert.Equal(5, made);
    }

    [Fact]
    public async Task WhatAHandlerDoesOutsideItsStateHappensAgainForAReply()
    {
        var filled = 0;
        Serve();
        var cup = ServeCup(() => filled++);
        Get("a").Tell(new Put(10));
        await _test.SettleAsync(Cancellation);

        cup.Tell(new Draw(new JarId("a"), 4));
        cup.Tell(new Draw(new JarId("a"), 7));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(4, filled);
        Assert.Equal(new CupState(4, 1), (await cup.LookAsync(Cancellation)).Require());
        Assert.Equal(6, await CountAsync("a"));
    }

    [Fact]
    public async Task AHandlerThatFailsAndThenHandlesWhatItWasSentIsRight()
    {
        var (arrivals, fillings) = (0, 0);
        Serve(coins => ThrowUntil(9, coins < 0 ? ++arrivals : 9));
        var cup = ServeCup(() => ThrowUntil(9, ++fillings));

        cup.Tell(new Draw(new JarId("a"), 4));
        await _test.SettleAsync(Cancellation);

        Assert.Equal(new CupState(0, 1), (await cup.LookAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task ATestsOwnClockNeedNotMoveForAMessageToBeTriedAgain()
    {
        await using var test = new ActorTest(new StoppedClock());
        var arrivals = 0;
        test.Serve(JarMessage.Kind, (node, _) => new Jar(node, _ => ThrowUntil(4, ++arrivals)));

        test.Get(JarMessage.Kind, new JarId("a")).Tell(new Pour(new JarId("b"), 5));
        await test.SettleAsync(Cancellation);

        Assert.Equal(5, (await test.Get(JarMessage.Kind, new JarId("b")).CountAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task SettlingFailsWithWhatAHandlerGoesOnThrowing()
    {
        var isCracked = true;
        Serve(_ => ThrowUntil(1, isCracked ? 0 : 1));

        Get("a").Tell(new Pour(new JarId("b"), 5));
        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.Equal("Failed: '/jars/b'. (The jar is cracked.)", error.Message);

        // It is still tried, so it fails again, until it is handled.
        await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));
        isCracked = false;
        await _test.TakeFailuresAsync(Cancellation);
        await _test.SettleAsync(Cancellation);
        Assert.Equal(5, await CountAsync("b"));
    }

    [Fact]
    public async Task SettlingFailsWithWhatTheHandlerOfAReplyGoesOnThrowing()
    {
        Serve();
        var cup = ServeCup(() => ThrowUntil(1, 0));

        cup.Tell(new Draw(new JarId("a"), 1));
        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.Equal("Failed: '/cups/cup'. (The jar is cracked.)", error.Message);
    }

    [Fact]
    public async Task AMessageThatIsOnlyToldFailsTheTestAtOnce()
    {
        var handled = 0;
        Serve(_ => ThrowUntil(2, ++handled));

        Get("a").Tell(new Put(5));

        await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));
        Assert.Equal(1, handled);
    }

    [Fact]
    public async Task ACommandThatFailsAndIsNotGivenAgainFailsTheTest()
    {
        var handled = 0;
        Serve(_ => ThrowUntil(2, ++handled));
        var command = new CommandId("orders", 1);

        Assert.IsType<DeliveryOutcome.Failed>(await Get("a").DeliverAsync(new Put(5), null, command, Cancellation));
        await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        handled = 0;
        Assert.IsType<DeliveryOutcome.Failed>(await Get("a").DeliverAsync(new Put(5), null, command, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await Get("a").DeliverAsync(new Put(5), null, command, Cancellation));
        await _test.SettleAsync(Cancellation);
    }

    [Fact]
    public async Task AMessageSetAsideFailsTheTestButARefusedSaveSetsNoneAside()
    {
        var isCracked = false;
        _test.Serve(JarMessage.Kind, (node, _) => new Jar(node, _ => ThrowUntil(1, isCracked ? 0 : 1)), new SpawnOptions { SetAsideAfter = 1 });

        Get("a").Tell(new Pour(new JarId("b"), 5));
        await _test.SettleAsync(Cancellation);
        Assert.Equal(5, await CountAsync("b"));

        isCracked = true;
        Get("a").Tell(new Pour(new JarId("b"), 5));
        var failure = Assert.Single(await _test.TakeFailuresAsync(Cancellation));
        Assert.IsType<MessageStuckException>(failure.Error);
        await _test.SettleAsync(Cancellation);
    }

    [Fact]
    public async Task AFailureTheTestExpectsCanBeTaken()
    {
        Serve(_ => throw new InvalidOperationException("The jar is cracked."));

        _ = await Get("a").DeliverAsync(new Put(1), null, null, Cancellation);

        Assert.Equal("/jars/a", Assert.Single(await _test.TakeFailuresAsync(Cancellation)).Actor.ToString());
        await _test.SettleAsync(Cancellation);
    }

    [Fact]
    public void AKeyThatWasNeverGivenAValueIsRefused()
    {
        Serve();

        Assert.Throws<ArgumentException>(() => _test.Get(JarMessage.Kind, default));
    }

    [Fact]
    public void AKindThatIsNotServedHasNoActors()
    {
        Assert.Throws<InvalidOperationException>(() => Get("a"));
    }

    private static void ThrowUntil(int needed, int count)
    {
        if (count < needed)
        {
            throw new InvalidOperationException("The jar is cracked.");
        }
    }

    private IActorRef<CupMessage> ServeCup(Action filling)
    {
        _test.Serve(CupMessage.Kind, _ => new Cup(filling));
        return _test.Get(CupMessage.Kind, "cup");
    }

    private void Serve(Action<int>? arrived = null) => _test.Serve(JarMessage.Kind, (node, _) => new Jar(node, arrived ?? (_ => { })));

    private IActorRef<JarMessage> Get(string key) => _test.Get(JarMessage.Kind, new JarId(key));

    private async Task<int> CountAsync(string key) => (await Get(key).CountAsync(Cancellation)).Require();
}
