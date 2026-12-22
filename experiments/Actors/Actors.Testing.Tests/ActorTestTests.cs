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
        first.Put(100);
        for (var coins = 1; coins <= 10; coins++)
        {
            first.Pour(new JarId("b"), coins);
        }

        await _test.SettleAsync(Cancellation);

        Assert.Equal(45, await CountAsync("a"));
        Assert.Equal(55, await CountAsync("b"));
        Assert.Equal(55, (await first.CountOfAsync(new JarId("b"), Cancellation)).Require());
    }

    [Fact]
    public async Task WhatAnActorKeepsOutsideItsStateIsGoneByTheNextMessage()
    {
        _test.Serve(JarMessage.Kind, (_, _) => new HidingJar());

        Get("a").Put(5);

        Assert.Equal(0, await CountAsync("a"));
    }

    [Fact]
    public async Task ADurableMessageIsHandledTwiceByAnActorThatKeepsNoState()
    {
        _test.Serve(JarMessage.Kind, (node, key) => key.Name == "loose" ? new LooseJar() : new Jar(node, _ => { }));

        Get("a").Pour(new JarId("loose"), 5);
        await _test.SettleAsync(Cancellation);

        Assert.Equal(10, await CountAsync("loose"));
    }

    [Fact]
    public async Task WhatAHandlerDoesOutsideItsStateHappensAgainForADurableMessage()
    {
        var charged = 0;
        Serve(_ => Interlocked.Increment(ref charged));

        Get("a").Pour(new JarId("b"), 5);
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
    public async Task AMessageThatIsOnlyToldArrivesOnce()
    {
        var handled = 0;
        Serve(_ => Interlocked.Increment(ref handled));

        Get("a").Put(5);
        await _test.SettleAsync(Cancellation);

        Assert.Equal(1, handled);
    }

    [Fact]
    public async Task AnActorIsNotStartedAgainUnderItsWork()
    {
        var arrived = new TaskCompletionSource<int>();
        Serve(arrived.SetResult);

        Get("a").PutLater(5);

        Assert.Equal(0, await CountAsync("a"));
        Assert.Equal(5, await arrived.Task.WaitAsync(Cancellation));
        Assert.Equal(5, await CountAsync("a"));
    }

    [Fact]
    public async Task ASaveThatFailsUndoesTheHandlerAndWhatItSent()
    {
        Serve();
        Get("a").Put(10);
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
        _test.Serve(CupMessage.Kind, (node, _) =>
        {
            Interlocked.Increment(ref made);
            return new Cup(node);
        });

        _test.Get(CupMessage.Kind, "cup").Draw(new JarId("a"), 1);
        await _test.SettleAsync(Cancellation);

        // At first, after what it was told, and after the reply.
        Assert.Equal(3, made);
    }

    [Fact]
    public async Task AReplyIsHandledOnceThoughSavesFail()
    {
        // Before the cup saves what it does on the reply this gives.
        Serve(coins =>
        {
            if (coins < 0)
            {
                _test.FailNextSave(CupMessage.Kind, "cup");
            }
        });
        _test.Serve(CupMessage.Kind, (node, _) => new Cup(node));
        var cup = _test.Get(CupMessage.Kind, "cup");
        Get("a").Put(10);
        await _test.SettleAsync(Cancellation);

        cup.Draw(new JarId("a"), 4);
        await _test.SettleAsync(Cancellation);
        cup.Draw(new JarId("a"), 7);

        await _test.SettleAsync(Cancellation);

        Assert.Equal(new CupState(4, 1), (await cup.LookAsync(Cancellation)).Require());
        Assert.Equal(6, await CountAsync("a"));
    }

    [Fact]
    public async Task SettlingFailsWithWhatAHandlerThrew()
    {
        Serve(_ => throw new InvalidOperationException("The jar is cracked."));

        Get("a").Pour(new JarId("b"), 5);
        var error = await Assert.ThrowsAsync<AggregateException>(() => _test.SettleAsync(Cancellation));

        Assert.StartsWith("Failed: '/jars/b'", error.Message, StringComparison.Ordinal);
        Assert.Equal("The jar is cracked.", error.InnerExceptions[0].Message);
    }

    [Fact]
    public async Task AFailureTheTestExpectsCanBeTaken()
    {
        Serve(_ => throw new InvalidOperationException("The jar is cracked."));

        await Get("a").DeliverAsync(new Put(1), null, null, Cancellation);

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

    private void Serve(Action<int>? arrived = null) => _test.Serve(JarMessage.Kind, (node, _) => new Jar(node, arrived ?? (_ => { })));

    private IActorRef<JarMessage> Get(string key) => _test.Get(JarMessage.Kind, new JarId(key));

    private async Task<int> CountAsync(string key) => (await Get(key).CountAsync(Cancellation)).Require();
}
