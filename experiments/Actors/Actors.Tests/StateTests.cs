namespace Meadowlark.Foundation.Actors.Tests;

public sealed class StateTests : IAsyncDisposable
{
    private const string Path = Purses.Path;
    private static readonly SpawnOptions Resuming = new() { Supervision = (_, _) => new SupervisorDirective.Resume() };
    private static readonly SpawnOptions Restarting = new() { Supervision = (_, _) => new SupervisorDirective.Restart(100, TimeSpan.FromMinutes(1)) };

    private readonly Purses _purses = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _purses.DisposeAsync();

    [Fact]
    public async Task AnActorStartsFromTheStateItLastSaved()
    {
        var purse = await StartAsync();
        purse.Tell(new Put(5));
        Assert.Equal(5, await CoinsAsync(purse));

        Assert.Equal(5, await CoinsAsync(await StartAsync()));
        Assert.Equal("""{"state":{"coins":5,"owner":null},"commands":{}}""", _purses.Store[Path]);
    }

    [Fact]
    public async Task AMessageThatChangesNothingIsNotSaved()
    {
        Assert.Equal(0, await CoinsAsync(await StartAsync()));

        Assert.Equal(0, _purses.Store.Saves);
    }

    [Fact]
    public async Task AReplyWaitsUntilTheStateItTellsOfIsSaved()
    {
        var saving = new TaskCompletionSource();
        _purses.Store.BeforeSave = saving.Task;
        var purse = await StartAsync();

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
        var purse = await StartAsync(resume ? Resuming : Restarting);
        purse.Tell(new Put(5));

        var taken = await purse.TakeAsync(3, true, Cancellation);

        Assert.IsType<AskOutcome<int>.Failed>(taken);
        Assert.Equal(5, await CoinsAsync(purse));
    }

    [Fact]
    public async Task AStateChangedElsewhereIsNotOverwritten()
    {
        var purse = await StartAsync(Resuming);
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));
        _purses.Store[Path] = """{"state":{"coins":100,"owner":null},"commands":{}}""";

        Assert.IsType<DeliveryOutcome.Failed>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));

        Assert.Equal(101, await CoinsAsync(purse));
    }

    [Fact]
    public async Task ACommandGivenAgainIsHandledOnceEvenAfterARestart()
    {
        var first = new CommandId("bank", 1);
        var purse = await StartAsync();
        _ = await purse.DeliverAsync(new Put(5), null, first, Cancellation);
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));
        purse = await StartAsync();

        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));
        _ = await purse.DeliverAsync(new Put(5), null, new CommandId("bank", 2), Cancellation);
        _ = await purse.DeliverAsync(new Put(5), null, new CommandId("other", 1), Cancellation);

        Assert.Equal(15, await CoinsAsync(purse));
    }

    [Fact]
    public async Task ACommandWhoseSaveWasDoneButNotAnsweredIsNotHandledTwice()
    {
        var first = new CommandId("bank", 1);
        var purse = await StartAsync();
        _purses.Store.LoseNextAnswer = true;

        Assert.IsType<DeliveryOutcome.Failed>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));

        Assert.Equal(5, await CoinsAsync(purse));
    }

    [Fact]
    public async Task ACommandWhoseHandlerFailsIsNotCountedAsHandled()
    {
        var purse = await StartAsync();
        var failing = new Take(1, true);
        var first = new CommandId("bank", 1);

        Assert.IsType<DeliveryOutcome.Failed>(await purse.DeliverAsync(failing, null, first, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await purse.DeliverAsync(new Put(5), null, first, Cancellation));

        Assert.Equal(5, await CoinsAsync(purse));
    }

    [Fact]
    public async Task AStateSavedBeforeItGainedANullablePropertyIsStillRead()
    {
        _purses.Store[Path] = """{"state":{"coins":7},"commands":{}}""";

        Assert.Equal(7, await CoinsAsync(await StartAsync()));
    }

    [Fact]
    public async Task AStateThatCannotBeReadStopsTheActorAndIsLeftAsItWas()
    {
        const string Old = """{"state":{"money":7},"commands":{}}""";
        _purses.Store[Path] = Old;
        var purse = await StartAsync();

        Assert.IsType<DeliveryOutcome.NotAccepted>(await purse.DeliverAsync(new Put(1), null, null, Cancellation));

        Assert.Contains("'money'", Assert.IsType<FormatException>(_purses.Failed.First()).Message, StringComparison.Ordinal);
        Assert.Equal(Old, _purses.Store[Path]);
    }

    private static async Task<int> CoinsAsync(IActorRef<PurseMessage> purse) => (await purse.LookAsync(Cancellation)).Require();

    private Task<IActorRef<PurseMessage>> StartAsync(SpawnOptions? options = null) => _purses.StartAsync(options);
}
