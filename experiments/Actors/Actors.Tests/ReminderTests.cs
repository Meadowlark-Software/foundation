using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Messages an actor gives itself for later, which outlive it and its process.</summary>
public sealed class ReminderTests : IAsyncDisposable
{
    private const string Name = "here";
    private const string TallyPath = "/tallies/t";

    private readonly JumpingClock _time = new();
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly ConcurrentQueue<CommandId?> _added = new();
    private readonly ConcurrentQueue<Exception> _failed = new();
    private bool _isFailing;
    private ActorNode? _node;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        if (_node is not null)
        {
            await _node.DisposeAsync();
        }
    }

    [Fact]
    public async Task AReminderComesWhenDueThoughTheActorStoppedForBeingIdle()
    {
        await GiveAsync(await StartAsync(), new AddIn(5, 60, ThenFail: false));

        await PassAsync(59);
        Assert.Empty(_added);

        await PassAsync(2);
        await UntilAsync(() => Total == 5);
        await PassAsync(120);
        Assert.Single(_added);
        await UntilAsync(() => !_store.Marked.Any());
    }

    [Theory]
    [InlineData(10)]
    [InlineData(100)]
    public async Task AReminderComesThoughItsNodeWasDown(int minutesDown)
    {
        var node = await StartAsync();
        await GiveAsync(node, new AddIn(5, 60, ThenFail: false));
        await node.DisposeAsync();
        await PassAsync(minutesDown);
        Assert.Equal([TallyPath], _store.Marked);

        await StartAsync();
        await PassAsync(60);

        await UntilAsync(() => Total == 5);
        Assert.Single(_added);
    }

    [Fact]
    public async Task AReminderComesThoughTheClockPassesItJustAsItStartsToWait()
    {
        var node = await StartAsync();
        _time.JumpBeforeNextLongTimer();

        // Only told, as the jump would also end a wait for whether it is handled.
        node.Get(TallyMessage.Kind, "t").Tell(new AddIn(5, 60, ThenFail: false));

        // The clock stands still from then on, as a test's own does.
        var started = TimeProvider.System.GetTimestamp();
        while (Total != 5 && TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }

        Assert.True(_time.HasJumped);
        Assert.Equal(5, Total);
    }

    [Fact]
    public async Task ToRemindAgainPutsItOffAndAnotherMessageIsAReminderOfItsOwn()
    {
        var node = await StartAsync();
        await GiveAsync(node, new AddIn(5, 60, ThenFail: false));
        await GiveAsync(node, new AddIn(7, 60, ThenFail: false));
        await PassAsync(50);
        await GiveAsync(node, new AddIn(5, 60, ThenFail: false));

        await PassAsync(20);
        await UntilAsync(() => Total == 7);
        Assert.Single(_added);

        await PassAsync(45);
        await UntilAsync(() => Total == 12);
        Assert.Equal(2, _added.Count);
    }

    [Fact]
    public async Task AReminderThatIsCancelledOrWhoseHandlerFailedDoesNotCome()
    {
        var node = await StartAsync();
        await GiveAsync(node, new AddIn(5, 60, ThenFail: false));
        await GiveAsync(node, new DoNotAdd(5));
        Assert.IsType<DeliveryOutcome.Failed>(await node.Get(TallyMessage.Kind, "t").DeliverAsync(new AddIn(7, 60, ThenFail: true), null, null, Cancellation));

        await PassAsync(120);

        Assert.Empty(_added);
        Assert.Null(_store[TallyPath]);
    }

    [Fact]
    public async Task AReminderIsHandledAgainUntilThatIsSavedAndIsTheSameEachTime()
    {
        await GiveAsync(await StartAsync(), new AddIn(5, 60, ThenFail: false));
        _isFailing = true;
        await PassAsync(61);
        await UntilAsync(
            () =>
            {
                _time.Advance(TimeSpan.FromSeconds(30));
                return _failed.OfType<MessageStuckException>().Any();
            });
        _store.LoseNextAnswer = true;
        _isFailing = false;

        await UntilAsync(
            () =>
            {
                _time.Advance(TimeSpan.FromSeconds(30));
                return Total == 5;
            });
        await PassAsync(10);

        Assert.StartsWith($"{TallyPath}@", Assert.Single(_added.Distinct())?.Source, StringComparison.Ordinal);
        Assert.Equal(5, Total);
        Assert.DoesNotContain("reminders", _store[TallyPath], StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyAnActorOnANodeCanBeReminded()
    {
        await using var system = new ChannelActorSystem(_time, Ignored.Failure, _store);
        var alone = system.Spawn("alone", () => new Tally(() => Task.CompletedTask, _ => { }));

        Assert.IsType<DeliveryOutcome.Failed>(await alone.DeliverAsync(new AddIn(5, 60, ThenFail: false), null, null, Cancellation));
    }

    private int Total => _store[TallyPath] is { } saved ? System.Text.Json.JsonElement.Parse(saved).GetProperty("state").GetProperty("total").GetInt32() : 0;

    private static async Task GiveAsync(ActorNode node, TallyMessage message) =>
        Assert.IsType<DeliveryOutcome.Handled>(await node.Get(TallyMessage.Kind, "t").DeliverAsync(message, null, null, Cancellation));

    private async Task PassAsync(int minutes)
    {
        // In steps, with time for what each has the actor do.
        for (var minute = 0; minute < minutes; minute++)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, Cancellation);
        }
    }

    private async Task<ActorNode> StartAsync()
    {
        var node = new ActorNode(
            new ActorNodeOptions { Name = Name, ActorFailed = (_, error) => _failed.Enqueue(error) },
            new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["tallies"] = [Name] }),
            _network,
            _time,
            _store);
        _node = node;
        node.Serve(TallyMessage.Kind, _ => new Tally(() => Task.CompletedTask, Adding), new SpawnOptions { Supervision = (_, _) => new SupervisorDirective.Resume() });
        await node.StartAsync(Cancellation);
        return node;
    }

    private void Adding(CommandId? command)
    {
        _added.Enqueue(command);
        if (_isFailing)
        {
            throw new InvalidOperationException("The tally is lost.");
        }
    }

    private async Task UntilAsync(Func<bool> isDone)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"{_store[TallyPath]}, added {_added.Count}, marked: {string.Join(", ", _store.Marked)}, failed: {string.Join("; ", _failed)}");
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }
}
