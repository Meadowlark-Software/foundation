using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>No failure goes unheard, and one message's failure is not another's.</summary>
public sealed class FailureTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly ConcurrentQueue<(string Actor, Exception Error)> _failed = new();
    private readonly List<ActorNode> _nodes = [];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Fact]
    public async Task AnActorThatKeepsFailingGoesOnWithWhatItAccepted()
    {
        var node = await StartAsync(node => node.Serve(TallyMessage.Kind, _ => Tally()));
        var tally = node.Get(TallyMessage.Kind, "t");

        for (var each = 0; each < 10; each++)
        {
            Assert.IsType<TellOutcome.Accepted>(tally.Tell(new Add(13)));
            Assert.IsType<TellOutcome.Accepted>(tally.Tell(new Add(1)));
        }

        Assert.Equal(10, (await tally.GetTallyAsync(Cancellation)).Require());
        Assert.Equal(10, _failed.Count);
        Assert.All(_failed, each => Assert.Equal("/tallies/t", each.Actor));
    }

    [Fact]
    public async Task WhatAHandlerThrowsIsToldBeforeItsAskerHears()
    {
        var node = await StartAsync(node => node.Serve(TallyMessage.Kind, _ => Tally()));

        var outcome = await node.Get(TallyMessage.Kind, "t").AddAsync(13, Cancellation);

        Assert.IsType<AskOutcome<int>.Failed>(outcome);
        Assert.IsType<InvalidOperationException>(Assert.Single(_failed).Error);
        Assert.Contains(nameof(ActorNodeOptions.ActorFailed), Assert.Throws<InvalidOperationException>(() => outcome.Require()).Message, StringComparison.Ordinal);
    }

    /// <summary>The sender was once answered first, so a test that looked for the failure then failed at random.</summary>
    [Fact]
    public async Task AStateThatCannotBeReadIsToldBeforeItsSenderHears()
    {
        using var answered = new ManualResetEventSlim();
        var reports = 0;
        var isAnsweredFirst = false;
        await using var node = new ActorNode(
            new ActorNodeOptions
            {
                Name = "a",
                ActorFailed = (_, _) =>
                {
                    // Long enough for an answer that does not wait for this to arrive.
                    isAnsweredFirst |= answered.Wait(TimeSpan.FromMilliseconds(200), Cancellation);
                    reports++;
                },
            },
            new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["tallies"] = ["a"] }),
            _network,
            _time,
            _store);
        node.Serve(TallyMessage.Kind, _ => Tally());
        _store["/tallies/t"] = "nonsense";
        await node.StartAsync(Cancellation);

        var outcome = await node.Get(TallyMessage.Kind, "t").DeliverAsync(new Add(1), null, null, Cancellation);
        answered.Set();

        Assert.IsType<DeliveryOutcome.NotAccepted>(outcome);
        Assert.False(isAnsweredFirst);

        // It is delivered once more to a new actor, which fails too.
        Assert.Equal(2, reports);
    }

    [Fact]
    public async Task AReportThatThrowsDoesNotStopTheActor()
    {
        await using var node = new ActorNode(
            new ActorNodeOptions { Name = "a", ActorFailed = (_, _) => throw new TimeZoneNotFoundException() },
            new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["tallies"] = ["a"] }),
            _network,
            _time,
            _store);
        node.Serve(TallyMessage.Kind, _ => Tally());
        await node.StartAsync(Cancellation);
        var tally = node.Get(TallyMessage.Kind, "t");

        Assert.IsType<AskOutcome<int>.Failed>(await tally.AddAsync(13, Cancellation));

        Assert.Equal(0, (await tally.GetTallyAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task WhatAnActorThatIsStoppedForAFailureHadAcceptedIsReportedLost()
    {
        // Every node has a meter of the same name, so only that of the one made here is listened to.
        var isMakingNode = new AsyncLocal<bool>();
        var dropped = 0L;
        using var listener = new MeterListener
        {
            InstrumentPublished = (instrument, listening) =>
            {
                if (isMakingNode.Value && instrument.Name == "actors.messages.dropped")
                {
                    listening.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((_, count, _, _) => Interlocked.Add(ref dropped, count));
        listener.Start();
        isMakingNode.Value = true;
        var stop = new SpawnOptions { Supervision = (_, _) => new SupervisorDirective.Stop() };
        var release = new TaskCompletionSource();
        var node = await StartAsync(node => node.Serve(TallyMessage.Kind, _ => new Tally(() => release.Task, _ => { }), stop));
        var tally = node.Get(TallyMessage.Kind, "t");
        tally.Tell(new AddSlowly());
        tally.Tell(new Add(13));
        tally.Tell(new Add(1));
        tally.Tell(new Add(2));
        release.SetResult();

        await UntilAsync(() => _failed.Any(each => each.Error is MessagesLostException));

        var lost = Assert.Single(_failed, each => each.Error is MessagesLostException).Error;
        Assert.Contains("2 messages", lost.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidOperationException>(lost.InnerException);
        Assert.Equal(2, Interlocked.Read(ref dropped));
    }

    [Fact]
    public async Task AnActorThatFailsEachTimeItStartsIsNotStartedForGood()
    {
        var starts = 0;
        await using var system = new ChannelActorSystem(_time, Tell);
        var faulty = system.Spawn("faulty", () => new Faulty(() => starts++));

        await UntilAsync(() => faulty.Tell(new Add(1)) is TellOutcome.Stopped);

        // As it started, and at each of three restarts.
        await UntilAsync(() => _failed.Count(each => each.Error is InvalidOperationException) == 4);
        Assert.Equal(4, starts);
    }

    [Fact]
    public async Task WhatWorkAndTheLastSignalThrowIsToldToo()
    {
        await using var system = new ChannelActorSystem(_time, Tell);
        var hasty = system.Spawn("hasty", () => new Hasty());

        hasty.Tell(new Increment());
        await UntilAsync(() => _failed.Any(each => each.Error is TimeZoneNotFoundException));
        await Assert.ThrowsAsync<NotSupportedException>(() => system.StopAsync(hasty));

        await UntilAsync(() => _failed.Any(each => each.Error is NotSupportedException));
        Assert.All(_failed, each => Assert.Equal("/hasty", each.Actor));
    }

    [Fact]
    public async Task ANodeRefusesToServeWhatItCannotKeepOrPublish()
    {
        await using var bare = new ActorNode(new ActorNodeOptions { Name = "bare", ActorFailed = Tell }, new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["tallies"] = ["bare"] }), _network, _time);
        await using var logless = Make("logless");

        Assert.Contains(nameof(INodeStore), Assert.Throws<InvalidOperationException>(() => bare.Serve(TallyMessage.Kind, _ => Tally())).Message, StringComparison.Ordinal);
        Assert.Contains(nameof(IEventLog), Assert.Throws<InvalidOperationException>(() => logless.Serve(BoxMessage.Kind, _ => new Box())).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhatAnActorLacksIsToldThoughItsClassIsNotKnownWhenServed()
    {
        var node = await StartAsync(node => node.Serve(BoxMessage.Kind, _ => (IActorRole<BoxMessage>)new Box()));

        node.Get(BoxMessage.Kind, "box").Tell(new Pack(1, null));

        await UntilAsync(() => !_failed.IsEmpty);
        Assert.Contains(nameof(IEventLog), Assert.Single(_failed).Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TwoKindsOfOneNameAreRefused()
    {
        await using var node = Make("a");
        node.Serve(TallyMessage.Kind, _ => Tally());

        var refused = Assert.Throws<InvalidOperationException>(() => node.Serve(TallyMessage.Kind, _ => Tally()));

        Assert.Contains("'tallies' is already served", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OneObjectCannotBeTwoActors()
    {
        var one = Tally();
        var node = await StartAsync(node => node.Serve(TallyMessage.Kind, _ => one));
        Assert.Equal(1, (await node.Get(TallyMessage.Kind, "a").AddAsync(1, Cancellation)).Require());

        Assert.IsType<AskOutcome<int>.NotAccepted>(await node.Get(TallyMessage.Kind, "b").GetTallyAsync(Cancellation));

        Assert.Contains("a new one each time", Assert.Single(_failed).Error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANodeThatHasNotStartedSaysSoWhenItIsUsed()
    {
        await using var node = Make("a");
        node.Serve(TallyMessage.Kind, _ => Tally());
        var tally = node.Get(TallyMessage.Kind, "t");

        Assert.Contains(nameof(ActorNode.StartAsync), Assert.Throws<InvalidOperationException>(() => tally.Tell(new Add(1))).Message, StringComparison.Ordinal);

        await node.StartAsync(Cancellation);
        Assert.Equal(1, (await tally.AddAsync(1, Cancellation)).Require());
    }

    [Fact]
    public async Task ARequestThatCannotBePassedOnIsRefusedAtOnce()
    {
        await using var system = new ChannelActorSystem(_time, Tell);
        var stopped = system.Spawn("stopped", () => new Counter(new EventLog()));
        await system.StopAsync(stopped);
        var front = system.Spawn("front", () => new Front(stopped));

        var outcome = await front.CountForAsync(Cancellation);

        Assert.IsType<TellOutcome.Stopped>(Assert.IsType<AskOutcome<int>.NotAccepted>(outcome).Reason);
        Assert.Equal(-1, (await front.CountOrElseAsync(Cancellation)).Require());
    }

    private static Tally Tally() => new(() => Task.CompletedTask, _ => { });

    private void Tell(ActorPath actor, Exception error) => _failed.Enqueue((actor.ToString(), error));

    private ActorNode Make(string name)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Tell }, new ActorBackend(_network, _store), _time);
        _nodes.Add(node);
        return node;
    }

    private async Task<ActorNode> StartAsync(Action<ActorNode> serve)
    {
        var node = Make("a");
        serve(node);
        await node.StartAsync(Cancellation);
        return node;
    }

    private static async Task UntilAsync(Func<bool> isDone)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10));
            await Task.Delay(TimeSpan.FromMilliseconds(2), TimeProvider.System, Cancellation);
        }
    }
}
