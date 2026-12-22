namespace Meadowlark.Foundation.Actors.Tests;

public sealed class StateTests : IAsyncDisposable
{
    private const string Path = "/purse";
    private static readonly SpawnOptions Resuming = new() { Supervision = (_, _) => new SupervisorDirective.Resume() };
    private static readonly SpawnOptions Restarting = new() { Supervision = (_, _) => new SupervisorDirective.Restart(100, TimeSpan.FromMinutes(1)) };

    private readonly InMemoryStore _store = new();
    private readonly ChannelActorSystem _system;

    public StateTests()
    {
        _system = new ChannelActorSystem(TimeProvider.System, _store);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _system.DisposeAsync();

    [Fact]
    public async Task AnActorStartsFromTheStateItLastSaved()
    {
        var purse = Spawn();
        purse.Put(5);
        Assert.Equal(5, await CoinsAsync(purse));
        await _system.StopAsync(purse);

        Assert.Equal(5, await CoinsAsync(Spawn()));
        Assert.Equal("""{"state":{"coins":5,"owner":null},"commands":{}}""", _store[Path]);
    }

    [Fact]
    public async Task AMessageThatChangesNothingIsNotSaved()
    {
        Assert.Equal(0, await CoinsAsync(Spawn()));

        Assert.Equal(0, _store.Saves);
    }

    [Fact]
    public async Task AReplyWaitsUntilTheStateItTellsOfIsSaved()
    {
        var saving = new TaskCompletionSource();
        _store.BeforeSave = saving.Task;
        var purse = Spawn();

        var taken = purse.TakeAsync(1, false, Cancellation).AsTask();
        await Task.Delay(TimeSpan.FromMilliseconds(50), TimeProvider.System, Cancellation);
        var early = taken.IsCompleted;
        saving.SetResult();

        Assert.False(early);
        Assert.Equal(-1, (await taken).Require());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFailedHandlerLeavesNoStateAndNoReply(bool resume)
    {
        var purse = Spawn(resume ? Resuming : Restarting);
        purse.Put(5);

        var taken = await purse.TakeAsync(3, true, Cancellation, TimeSpan.FromMilliseconds(100));

        Assert.IsType<AskOutcome<int>.TimedOut>(taken);
        Assert.Equal(5, await CoinsAsync(purse));
    }

    [Fact]
    public async Task AStateChangedElsewhereIsNotOverwritten()
    {
        var purse = Spawn(Resuming);
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));
        _store[Path] = """{"state":{"coins":100,"owner":null},"commands":{}}""";

        Assert.IsType<DeliveryOutcome.Failed>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));

        Assert.Equal(101, await CoinsAsync(purse));
    }

    [Fact]
    public async Task ACommandGivenAgainIsHandledOnceEvenAfterARestart()
    {
        var first = new CommandId("bank", 1);
        var purse = Spawn();
        await purse.DeliverAsync(new Put(5), null, first, Cancellation);
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));
        await _system.StopAsync(purse);
        purse = Spawn();

        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));
        await purse.DeliverAsync(new Put(5), null, new CommandId("bank", 2), Cancellation);
        await purse.DeliverAsync(new Put(5), null, new CommandId("other", 1), Cancellation);

        Assert.Equal(15, await CoinsAsync(purse));
    }

    [Fact]
    public async Task ACommandWhoseSaveWasDoneButNotAnsweredIsNotHandledTwice()
    {
        var first = new CommandId("bank", 1);
        var purse = Spawn();
        _store.LoseNextAnswer = true;

        Assert.IsType<DeliveryOutcome.Failed>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));

        Assert.Equal(5, await CoinsAsync(purse));
    }

    [Fact]
    public async Task ACommandWhoseHandlerFailsIsNotCountedAsHandled()
    {
        var purse = Spawn();
        var failing = new Take(1, true, new NoOne());
        var first = new CommandId("bank", 1);

        Assert.IsType<DeliveryOutcome.Failed>(await purse.DeliverAsync(failing, null, first, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));

        Assert.Equal(5, await CoinsAsync(purse));
    }

    [Fact]
    public async Task AStateSavedBeforeItGainedANullablePropertyIsStillRead()
    {
        _store[Path] = """{"state":{"coins":7},"commands":{}}""";

        Assert.Equal(7, await CoinsAsync(Spawn()));
    }

    [Fact]
    public async Task AStateThatCannotBeReadStopsTheActorAndIsLeftAsItWas()
    {
        const string Old = """{"state":{"money":7},"commands":{}}""";
        _store[Path] = Old;
        var purse = Spawn();

        Assert.IsType<DeliveryOutcome.NotAccepted>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));

        var error = await Assert.ThrowsAsync<FormatException>(() => _system.StopAsync(purse));
        Assert.Contains("'money'", error.Message, StringComparison.Ordinal);
        Assert.Equal(Old, _store[Path]);
    }

    [Fact]
    public async Task AnActorStartedByAHandlerThatFailedStillReplies()
    {
        var purse = Spawn(Resuming);
        var spawned = new TaskCompletionSource<IActorRef<CounterMessage>>();

        purse.SpawnThenFail(spawned);

        Assert.Equal(0, await (await spawned.Task).CountAsync());
    }

    [Fact]
    public async Task AnActorThatKeepsItsStateNeedsSomewhereToKeepIt()
    {
        await using var system = new ChannelActorSystem(TimeProvider.System);

        var error = Assert.Throws<InvalidOperationException>(() => system.Spawn("purse", () => new Purse()));

        Assert.Contains("IActorStore", error.Message, StringComparison.Ordinal);
    }

    private static async Task<int> CoinsAsync(IActorRef<PurseMessage> purse) => (await purse.LookAsync(Cancellation)).Require();

    private IActorRef<PurseMessage> Spawn(SpawnOptions? options = null) => _system.Spawn("purse", () => new Purse(), options);

    private sealed class NoOne : IReplyTo<int>
    {
        public void Reply(int reply)
        {
            // Nobody asked.
        }
    }
}
