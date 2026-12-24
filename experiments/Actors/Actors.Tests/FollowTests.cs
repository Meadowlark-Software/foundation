using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>One who follows an actor, whose clock stands still but where a test says otherwise, so that what comes was told and not looked up.</summary>
public sealed class FollowTests : IAsyncDisposable
{
    private static readonly string[] Everything = ["tallies", "boxes", "labels", "switches", "nappers"];

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly InMemoryEventLog _log = new();
    private readonly EventLog _seen = new();
    private readonly ConcurrentQueue<Exception> _failed = new();
    private readonly List<ActorNode> _nodes = [];
    private readonly TaskCompletionSource _slowly = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("a", false)]
    [InlineData("client", true)]
    [InlineData("client", false)]
    public async Task OneWhoWaitsIsToldWithoutTheClockMoving(string from, bool isFixed)
    {
        var placement = isFixed ? new RendezvousPlacement(Everything.ToDictionary(kind => kind, IReadOnlyList<string> (_) => ["a"])) : null;
        var node = await StartAsync("a", placement: placement);
        var asking = from == "a" ? node : await StartAsync("client", serves: false, placement: placement);
        await using var totals = asking.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        await using var states = asking.Get(SwitchMessage.Kind, "s").FollowIsOn(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(totals));
        Assert.False(await NextAsync(states));

        for (var total = 1; total <= 3; total++)
        {
            var next = await WaitingAsync(totals);
            await AddAsync(node, 0);
            Assert.False(next.IsCompleted);
            await AddAsync(node, 1);
            Assert.Equal(total, await next);
        }

        // One that keeps no state, too.
        var flipped = await WaitingAsync(states);
        (await node.Get(SwitchMessage.Kind, "s").FlipAsync(Cancellation)).Require();
        Assert.True(await flipped);
    }

    [Fact]
    public async Task AChangeRightAfterTheQuestionWasAnsweredIsNotMissed()
    {
        var node = await StartAsync("a");
        var tally = node.Get(TallyMessage.Kind, "t");
        await using var totals = tally.FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(totals));

        // While the actor waits for a save, the question and then the change arrive.
        var save = new TaskCompletionSource();
        _store.BeforeSave = save.Task;
        tally.Tell(new AddIn(100, 60, false));
        await UntilAsync(() => Task.FromResult(_store.Waiting == 1));
        var next = await WaitingAsync(totals);
        tally.Tell(new Add(1));
        _store.BeforeSave = Task.CompletedTask;
        save.SetResult();

        Assert.Equal(1, await next);
    }

    [Fact]
    public async Task AChangeThatArrivesWhileTheQuestionIsAnsweredIsSavedThoughNothingElseComes()
    {
        // The save of the change was once put off for the question, which came back behind it and saved nothing, so the change waited for good.
        var node = new ActorNode(
            new ActorNodeOptions { Name = "a", ActorFailed = (_, error) => _failed.Enqueue(error) },
            new RendezvousPlacement(Everything.ToDictionary(kind => kind, IReadOnlyList<string> (_) => ["a"])),
            _network,
            _time,
            _store);
        _nodes.Add(node);
        var answering = () => Task.CompletedTask;
        node.Serve(TallyMessage.Kind, _ => new SlowToAnswer(new Tally(() => _slowly.Task, _ => { }), () => answering()));
        await node.StartAsync(Cancellation);
        await using var totals = node.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(totals));

        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        answering = () =>
        {
            asked.TrySetResult();
            return answer.Task;
        };
        var next = NextAsync(totals);
        await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System, Cancellation);

        // As the actor cannot move, this is in its mailbox at once.
        var added = AddAsync(node, 1);
        answer.SetResult();

        await added;
        Assert.Equal(1, await next);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("client")]
    public async Task TheAnswerIsGivenNowAndEachTimeItIsAnother(string from)
    {
        var node = await StartAsync("a");
        var asking = from == "a" ? node : await StartAsync("client", serves: false);
        await using var totals = asking.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(totals));

        await AddAsync(node, 1);
        Assert.Equal(1, await NextAsync(totals));

        // Saved, but no other answer.
        await AddAsync(node, 0);
        await AddAsync(node, 2);
        Assert.Equal(3, await NextAsync(totals));

        // One who is slow gets only the last.
        await AddAsync(node, 4);
        await AddAsync(node, 5);
        await UntilAsync(async () => await NextAsync(totals) == 12);
        Assert.Empty(_failed);
    }

    [Fact]
    public async Task EveryOneOfManyFollowersIsTold()
    {
        var node = await StartAsync("a");
        var followers = Enumerable.Range(0, 200).Select(async _ =>
        {
            await foreach (var total in node.Get(TallyMessage.Kind, "t").FollowTally(Cancellation))
            {
                if (total == 50)
                {
                    return;
                }
            }
        }).ToList();

        await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => AddAsync(node, 1)));

        await Task.WhenAll(followers).WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System, Cancellation);
        Assert.Empty(_failed);
    }

    [Fact]
    public async Task WhatWasNotSavedIsNeverGiven()
    {
        var node = await StartAsync("a");
        await using var totals = node.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(totals));

        Assert.IsType<AskOutcome<int>.Failed>(await node.Get(TallyMessage.Kind, "t").AddAsync(13, Cancellation));
        await AddAsync(node, 1);

        Assert.Equal(1, await NextAsync(totals));
    }

    [Fact]
    public async Task AProjectionIsFollowedAsItIsGivenEvents()
    {
        var node = await StartAsync("a");
        await using var sums = node.Get(LabelMessage.Kind, "tea").FollowSum(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(sums));

        (await node.Get(BoxMessage.Kind, "box").PackAsync(3, "tea", Cancellation)).Require();

        var next = NextAsync(sums);
        await UntilAsync(() => Task.FromResult(next.IsCompleted));
        Assert.Equal(3, await next);
    }

    [Fact]
    public async Task ItGoesOnWhenTheActorMovesToAnotherNode()
    {
        var a = await StartAsync("a");
        var client = await StartAsync("client", serves: false);
        await using var totals = client.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        await AddAsync(client, 1);
        await UntilAsync(async () => await NextAsync(totals) == 1);
        var next = await WaitingAsync(totals);
        var before = _time.GetTimestamp();

        // Whichever has it then, the other is where it was or is to be.
        var b = await StartAsync("b");
        await a.DisposeAsync();
        await AddAsync(b, 1);

        // The client hears of it a moment later, which the clock must not run ahead of.
        await UntilAsync(async () => await client.Get(TallyMessage.Kind, "t").GetTallyAsync(Cancellation) is AskOutcome<int>.Replied, TimeSpan.Zero);
        await UntilAsync(() => Task.FromResult(next.IsCompleted), TimeSpan.FromMilliseconds(100));
        Assert.Equal(2, await next);

        // It was told that the actor went, and did not have to find out.
        Assert.InRange(_time.GetElapsedTime(before), TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task ItGoesOnWhenTheNodeOfTheActorIsLost()
    {
        var transport = new FreezingTransport(_network);
        _ = await StartAsync("a", transport: transport);
        var client = await StartAsync("client", serves: false);
        await using var totals = client.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        await AddAsync(client, 1);
        await UntilAsync(async () => await NextAsync(totals) == 1);

        await transport.GoDeafAsync();
        var next = NextAsync(totals);
        var b = await StartAsync("b");
        await UntilAsync(async () => await b.Get(TallyMessage.Kind, "t").AddAsync(1, Cancellation) is AskOutcome<int>.Replied);

        await UntilAsync(() => Task.FromResult(next.IsCompleted));
        Assert.Equal(2, await next);
        transport.Thaw();
    }

    [Fact]
    public async Task AnActorThatIsFollowedDoesNotStopForBeingIdleUntilItIsNot()
    {
        var node = await StartAsync("a");
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        await using var nudges = node.Get(NapperMessage.Kind, "n").FollowNudges(ending.Token).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(nudges));
        var next = NextAsync(nudges);

        for (var index = 0; index < 50; index++)
        {
            // Long enough for the follower to ask again, on a busy computer too, as the actor stops if nobody does for a second.
            await PassAsync();
            await Task.Delay(TimeSpan.FromMilliseconds(20), TimeProvider.System, Cancellation);
        }

        Assert.DoesNotContain("/nappers/n stopping", _seen.Entries);
        await ending.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => next);
        await UntilAsync(() => Task.FromResult(_seen.Entries.Contains("/nappers/n stopping")));
    }

    [Fact]
    public async Task AnActorThatDoesNotAnswerIsReportedAndStillFollowed()
    {
        var node = await StartAsync("a");
        _store.FailLoads = true;
        await using var totals = node.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        var next = NextAsync(totals);
        await UntilAsync(() => Task.FromResult(_failed.Any(each => each is MessageStuckException)));
        Assert.Contains("'/tallies/t' is followed, but did not answer 10 times in a row", _failed.OfType<MessageStuckException>().Single().Message, StringComparison.Ordinal);

        _store.FailLoads = false;
        await UntilAsync(() => Task.FromResult(next.IsCompleted));
        Assert.Equal(0, await next);
    }

    [Fact]
    public async Task ItEndsWithTheNodeThatWasAsked()
    {
        var node = await StartAsync("a");
        await using var totals = node.Get(TallyMessage.Kind, "t").FollowTally(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.Equal(0, await NextAsync(totals));
        var next = NextAsync(totals);

        await node.DisposeAsync();

        await UntilAsync(() => Task.FromResult(next.IsCompleted));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => next);
    }

    [Fact]
    public async Task OnlyAQuestionCanBeFollowed()
    {
        var node = await StartAsync("a");

        var error = Assert.Throws<ArgumentException>(() => node.Get(TallyMessage.Kind, "t").Follow<int>(new Add(1), Cancellation));

        Assert.StartsWith("Only a question can be followed", error.Message, StringComparison.Ordinal);
    }

    /// <returns>The next answer, by when the actor has the question and has nothing to say to it yet.</returns>
    private static async Task<Task<T>> WaitingAsync<T>(IAsyncEnumerator<T> answers)
    {
        var next = NextAsync(answers);
        await Task.Delay(TimeSpan.FromMilliseconds(50), TimeProvider.System, Cancellation);
        Assert.False(next.IsCompleted);
        return next;
    }

    private static async Task AddAsync(ActorNode node, int count)
    {
        // The clock that would end the wait stands still.
        var added = node.Get(TallyMessage.Kind, "t").AddAsync(count, Cancellation).AsTask();
        (await added.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System, Cancellation)).Require();
    }

    private static async Task<T> NextAsync<T>(IAsyncEnumerator<T> answers)
    {
        Assert.True(await answers.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System, Cancellation));
        return answers.Current;
    }

    private async Task<ActorNode> StartAsync(string name, bool serves = true, IActorTransport? transport = null, IActorPlacement? placement = null)
    {
        var options = new ActorNodeOptions { Name = name, ActorFailed = (_, error) => _failed.Enqueue(error) };
        var node = placement is null
            ? new ActorNode(options, new ActorBackend(transport ?? _network, _store, _log), _time)
            : new ActorNode(options, placement, transport ?? _network, _time, _store, _log);
        _nodes.Add(node);
        if (serves)
        {
            node.Serve(TallyMessage.Kind, _ => new Tally(() => _slowly.Task, _ => { }));
            node.Serve(BoxMessage.Kind, _ => new Box());
            node.Serve(LabelMessage.Kind, _ => new Label());
            node.Serve(SwitchMessage.Kind, _ => new Switch());
            node.Serve(NapperMessage.Kind, key => new Napper(key, _seen), new SpawnOptions { IdleTimeout = TimeSpan.FromSeconds(1) });
        }

        await node.StartAsync(Cancellation);
        return node;
    }

    private async Task PassAsync(TimeSpan? step = null)
    {
        _time.Advance(step ?? TimeSpan.FromSeconds(1));
        await Task.Delay(TimeSpan.FromMilliseconds(2), TimeProvider.System, Cancellation);
    }

    private async Task UntilAsync(Func<Task<bool>> isDone, TimeSpan? step = null)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(30), "It took too long.");
            await PassAsync(step);
        }
    }

    /// <summary>A tally that waits for something before it answers what it is.</summary>
    private sealed class SlowToAnswer : ISavedActor<TallyMessage, TallyState>
    {
        private readonly Tally _tally;
        private readonly Func<Task> _answering;

        public SlowToAnswer(Tally tally, Func<Task> answering)
        {
            _tally = tally;
            _answering = answering;
        }

        public TallyState State => _tally.State;

        public void WriteState(WireWriter writer) => ((IStateful)_tally).WriteState(writer);

        public void ReadState(WireReader reader) => ((IStateful)_tally).ReadState(reader);

        public async ValueTask Receive(TallyMessage message, ISavedContext<TallyMessage> context)
        {
            if (message is GetTally)
            {
                await _answering();
            }

            await _tally.Receive(message, context);
        }
    }
}
