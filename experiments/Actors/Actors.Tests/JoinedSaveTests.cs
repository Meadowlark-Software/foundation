using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Several messages that wait together, whose changes go in one save.</summary>
public sealed class JoinedSaveTests : IAsyncLifetime
{
    private readonly InMemoryStore _store = new();
    private readonly ActorNode _node;
    private readonly IActorRef<TallyMessage> _tally;
    private readonly TaskCompletionSource _slowly = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _startedSlowly = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _saving = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public JoinedSaveTests()
    {
        // A clock that stands still, so that no message takes too long to be joined.
        _node = new ActorNode(
            new ActorNodeOptions { Name = "a", ActorFailed = Ignored.Failure },
            new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["tallies"] = ["a"] }),
            new InMemoryNetwork(),
            new FakeTimeProvider(),
            _store);
        _node.Serve(TallyMessage.Kind, _ => new Tally(SlowlyAsync, _ => { }));
        _tally = _node.Get(TallyMessage.Kind, "t");
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _node.StartAsync(Cancellation);

    public async ValueTask DisposeAsync()
    {
        _store.FailSavesOf = null;
        _saving.TrySetResult();
        _slowly.TrySetResult();
        await _node.DisposeAsync();
    }

    [Fact]
    public async Task MessagesThatWaitForASaveShareTheNext()
    {
        var first = HoldFirstSave();
        var others = Enumerable.Range(0, 100).Select(_ => AskAsync(new Add(1))).ToList();
        _saving.SetResult();

        Assert.Equal(1, (await first).Require());
        Assert.Equal(Enumerable.Range(2, 100), (await Task.WhenAll(others)).Select(other => other.Require()));
        Assert.Equal(2, _store.Saves);
    }

    [Fact]
    public async Task NobodyIsToldOfAChangeBeforeItIsSaved()
    {
        var first = HoldFirstSave();
        Task[] others = [AskAsync(new Add(1)), AskAsync(new GetTally()), DeliverAsync(new Add(1), 1), DeliverAsync(new Add(1), 1)];
        var held = _saving;
        _saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _store.BeforeSave = _saving.Task;
        held.SetResult();
        _ = await first;
        await Task.Delay(TimeSpan.FromMilliseconds(50), TimeProvider.System, Cancellation);

        Assert.All(others, other => Assert.False(other.IsCompleted));

        _saving.SetResult();
        await Task.WhenAll(others);
        Assert.Contains("\"total\":3", _store["/tallies/t"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneThatFailsDoesNotFailTheOthers()
    {
        var first = HoldFirstSave();
        var before = AskAsync(new Add(2));
        var failing = AskAsync(new Add(13));
        var after = AskAsync(new Add(3));
        _saving.SetResult();
        _ = await first;

        Assert.Equal(3, (await before).Require());
        Assert.IsType<AskOutcome<int>.Failed>(await failing);
        Assert.Equal(6, (await after).Require());
        Assert.Contains("\"total\":6", _store["/tallies/t"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AllThatShareASaveFailWithItAndNoneIsCountedAsHandled()
    {
        var first = HoldFirstSave();
        var asked = AskAsync(new Add(2));
        var question = AskAsync(new GetTally());
        var given = DeliverAsync(new Add(3), 1);
        var again = DeliverAsync(new Add(3), 1);

        // The first is past where it could fail, as it waits to be saved.
        var held = _saving;
        _store.BeforeSave = Task.CompletedTask;
        _store.FailSavesOf = "/tallies/t";
        held.SetResult();
        _ = await first;

        Assert.IsType<AskOutcome<int>.Failed>(await asked);
        Assert.IsType<AskOutcome<int>.Failed>(await question);
        Assert.IsType<DeliveryOutcome.Failed>(await given);
        Assert.IsType<DeliveryOutcome.Failed>(await again);

        _store.FailSavesOf = null;
        Assert.IsType<DeliveryOutcome.Handled>(await DeliverAsync(new Add(3), 1));
        Assert.Contains("\"total\":4}", _store["/tallies/t"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OneThatWaitsForSomethingDoesNotKeepThoseBeforeItWaiting(bool cannotSave)
    {
        var first = HoldFirstSave();
        var before = AskAsync(new Add(2));
        var slow = DeliverAsync(new AddSlowly(), 1);
        var after = AskAsync(new Add(3));
        _store.BeforeSave = Task.CompletedTask;
        _store.FailSavesOf = cannotSave ? "/tallies/t" : null;
        _saving.SetResult();
        _ = await first;
        await _startedSlowly.Task.WaitAsync(Cancellation);

        if (cannotSave)
        {
            // It ran on a change that is now undone, so it is undone too.
            Assert.IsType<AskOutcome<int>.Failed>(await before);
            _store.FailSavesOf = null;
            _slowly.SetResult();
            Assert.IsType<DeliveryOutcome.Failed>(await slow);
            Assert.Equal(4, (await after).Require());
            return;
        }

        Assert.Equal(3, (await before).Require());
        Assert.False(slow.IsCompleted);
        _slowly.SetResult();
        Assert.IsType<DeliveryOutcome.Handled>(await slow);
        Assert.Equal(7, (await after).Require());
    }

    private async Task SlowlyAsync()
    {
        _startedSlowly.TrySetResult();
        await _slowly.Task;
    }

    /// <summary>Has a message wait for its save, so that what comes next waits behind it.</summary>
    private Task<AskOutcome<int>> HoldFirstSave()
    {
        _store.BeforeSave = _saving.Task;
        var first = AskAsync(new Add(1));
        SpinWait.SpinUntil(() => _store.Waiting == 1, TimeSpan.FromSeconds(5));
        return first;
    }

    private Task<AskOutcome<int>> AskAsync(TallyMessage message) => _tally.Ask<int>(message, null, Cancellation).AsTask();

    private Task<DeliveryOutcome> DeliverAsync(TallyMessage message, ulong number) => _tally.DeliverAsync(message, null, new CommandId("giver", number), Cancellation).AsTask();
}
