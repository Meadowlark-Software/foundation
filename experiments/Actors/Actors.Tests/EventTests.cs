using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Events that actors publish, and projections and reactions are given.</summary>
public sealed class EventTests : IAsyncDisposable
{
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly InMemoryEventLog _log = new();
    private readonly ConcurrentQueue<Exception> _failed = new();
    private readonly List<ActorNode> _nodes = [];
    private SpawnOptions? _boxOptions;

    // For a wait that is not to end by its limit, as the clock runs far ahead here.
    private static TimeSpan ALongTime => TimeSpan.FromHours(1);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Fact]
    public async Task AnEventIsPublishedOnceThoughTheLogFailsOrItsAnswerIsLost()
    {
        var node = await StartAsync("a");
        _log.FailAppends = 2;
        _log.LoseAnswers = 2;

        await PackAsync(node, "box", (1, "tea"), (2, "tea"), (3, "cup"));

        await UntilAsync(async () => await SumAsync(node, "tea") == 3 && await SumAsync(node, "cup") == 3);
        Assert.Equal(3, _log.Events.Count);
        Assert.Equal([1UL, 2UL, 3UL], _log.Events.Select(each => each.Number));
        Assert.Contains("\"events\":2", _store["/labels/tea"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHandlerThatFailsPublishesNothing()
    {
        var node = await StartAsync("a");

        Assert.IsType<DeliveryOutcome.Failed>(await node.Get(BoxMessage.Kind, "box").DeliverAsync(new Pack(13, "tea"), null, null, Cancellation));
        await PackAsync(node, "box", (1, "tea"));

        await CaughtUpAsync(node);
        Assert.Equal(1, await SumAsync(node, "tea"));
        Assert.Single(_log.Events);
    }

    [Fact]
    public async Task AProjectionIsGivenWhatCameBeforeItAndAReactionIsNot()
    {
        var publisher = await StartAsync("a", reads: false);
        await PackAsync(publisher, "box", (10, "tea"), (20, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 2));

        var node = await StartAsync("b");
        await CaughtUpAsync(node);
        Assert.Equal(30, await SumAsync(node, "tea"));
        Assert.Equal(0, await AlarmsAsync(node));

        await PackAsync(node, "box", (30, "tea"), (1, "tea"));
        await CaughtUpAsync(node);
        Assert.Equal(61, await SumAsync(node, "tea"));
        Assert.Equal(1, await AlarmsAsync(node));
        await UntilAsync(() => Task.FromResult(_store["/stores/alarms"]?.Contains("\"count\":1", StringComparison.Ordinal) is true));
    }

    [Fact]
    public async Task AReactionIsGivenAllThatIsPublishedOnceItsNodeStarted()
    {
        var node = await StartAsync("a");
        Assert.NotNull(_store["/=readers/alarms"]);
        _log.Add("box", BoxEvent.Stream.Encode(new Packed(10, null)));

        await CaughtUpAsync(node);
        Assert.Equal(1, await AlarmsAsync(node));
    }

    [Fact]
    public async Task AReactionIsGivenWhatHappenedWhileNoNodeRan()
    {
        var first = await StartAsync("a");
        await first.DisposeAsync();
        var publisher = await StartAsync("b", reads: false);
        await PackAsync(publisher, "box", (10, null));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 1));

        var node = await StartAsync("c");
        await CaughtUpAsync(node);
        Assert.Equal(1, await AlarmsAsync(node));
    }

    [Fact]
    public async Task AnotherNodeReadsOnWhenTheOneThatReadsStops()
    {
        var client = await StartAsync("client", reads: false);
        var labels = Enumerable.Range(0, 12).Select(each => $"l{each}").ToArray();
        var expected = labels.ToDictionary(label => label, _ => 0, StringComparer.Ordinal);
        for (var round = 0; round < 6; round++)
        {
            // Whichever of them reads, it is stopped every other time.
            var node = await StartAsync($"n{round}");
            foreach (var label in labels)
            {
                await PackAsync(client, $"box-{label}", (round + 1, label));
                expected[label] += round + 1;
            }

            if (round > 0)
            {
                await _nodes[^2].DisposeAsync();
            }
        }

        await CaughtUpAsync(client);
        foreach (var label in labels)
        {
            Assert.Equal(expected[label], await SumAsync(client, label));
            Assert.Contains("\"events\":6", _store[$"/labels/{label}"], StringComparison.Ordinal);
        }

        Assert.Equal(72, _log.Events.Count);
    }

    [Fact]
    public async Task AReactionWithoutAStateIsGivenAnEventOnceThoughItNamesAKeyTwice()
    {
        var rings = 0;
        var node = await StartAsync("a", serve: each => each.Serve(Bell.Kind, _ => new Bell(() => Interlocked.Increment(ref rings))));

        await PackAsync(node, "box", (1, null), (2, null));

        await CaughtUpAsync(node);
        await UntilAsync(async () => await node.CountUnreadAsync(Bell.Kind, Cancellation) == 0);
        Assert.Equal(2, rings);
    }

    [Fact]
    public async Task OneNodeReadsForEachKind()
    {
        for (var each = 0; each < 4; each++)
        {
            await StartAsync($"n{each}");
        }

        await PackAsync(_nodes[0], "box", (1, "tea"));
        await CaughtUpAsync(_nodes[0]);

        await UntilAsync(() => Task.FromResult(_log.Readers == 2));
    }

    [Fact]
    public async Task AReaderGoesOnFromWhereAnotherHasSaved()
    {
        var node = await StartAsync("a");
        await PackAsync(node, "box", (1, "tea"));
        await CaughtUpAsync(node);

        // As one that was frozen finds it.
        _store["/=readers/labels"] = """{"stream":"box-events","log":"1","last":0}""";
        await PackAsync(node, "box", (2, "tea"), (3, "tea"));

        await CaughtUpAsync(node);
        Assert.Equal(6, await SumAsync(node, "tea"));
        Assert.Contains("\"events\":3", _store["/labels/tea"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReaderGoesOnFromAPositionSavedBeforeItsStreamWasKept()
    {
        await PackAsync(await StartAsync("writer", reads: false), "box", (1, "tea"), (2, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 2));
        _store["/=readers/labels"] = """{"log":"1","last":1}""";

        var node = await StartAsync("a");

        await CaughtUpAsync(node);
        Assert.Equal(2, await SumAsync(node, "tea"));
        Assert.Equal("""{"stream":"box-events","log":"1","last":2}""", _store["/=readers/labels"]);
    }

    /// <param name="isIdle">Whether the actors have stopped again on the old one when it hears of the new one.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhatAnOldOwnerSavesAfterTheNewOneReadTheStateIsPublishedAndSeenThere(bool isIdle)
    {
        _boxOptions = new SpawnOptions { IdleTimeout = isIdle ? TimeSpan.FromSeconds(1) : null };
        string[] boxes = [.. Enumerable.Range(0, 12).Select(each => $"b{each}")];
        var old = await StartAsync("old", reads: false);
        foreach (var box in boxes)
        {
            await PackAsync(old, box, (1, null));
        }

        await UntilAsync(() => Task.FromResult(_store.AreAllSent));

        // The old one does not hear at once of the new one, which has read the state of those that are its own now.
        _network.LoseSendsTo = "old";
        var next = await StartAsync("next", reads: false);
        foreach (var box in boxes)
        {
            Assert.Equal(1, (await next.Get(BoxMessage.Kind, box).GetPackedAsync(Cancellation)).Require());
        }

        _log.FailAppends = int.MaxValue;
        foreach (var box in boxes)
        {
            await PackAsync(old, box, (1, null));
        }

        if (isIdle)
        {
            // It cannot see the other meanwhile.
            _store.AreClaimsDown = true;
            await PassUntilAsync(_time.GetUtcNow().AddSeconds(3));
            _store.AreClaimsDown = false;
        }

        // It looks for others every five seconds.
        _time.Advance(TimeSpan.FromSeconds(6));
        await PassUntilAsync(DateTimeOffset.UnixEpoch.AddYears(60).AddSeconds(15));
        _log.FailAppends = 0;

        await UntilAsync(() => Task.FromResult(_log.Events.Count == 24 && _store.AreAllSent));
        foreach (var box in boxes)
        {
            Assert.Equal(2, (await next.Get(BoxMessage.Kind, box).GetPackedAsync(Cancellation)).Require());
        }
    }

    [Fact]
    public async Task WhatAnOldOwnerSavedBeforeItDiedUnheardIsPublishedOnceANodeComesOrGoes()
    {
        string[] boxes = [.. Enumerable.Range(0, 12).Select(each => $"b{each}")];
        var before = new Dictionary<string, string?>(StringComparer.Ordinal);
        var after = new Dictionary<string, string?>(StringComparer.Ordinal);
        var old = await StartAsync("old", reads: false);
        foreach (var box in boxes)
        {
            await PackAsync(old, box, (1, null));
        }

        await UntilAsync(() => Task.FromResult(_store.AreAllSent));
        _log.FailAppends = int.MaxValue;
        foreach (var box in boxes)
        {
            before[box] = _store[$"/boxes/{box}"];
            await PackAsync(old, box, (1, null));
            after[box] = _store[$"/boxes/{box}"];
        }

        await old.DisposeAsync();
        foreach (var box in boxes)
        {
            _store[$"/boxes/{box}"] = before[box];
        }

        // The next one reads each state before the old one saves it last.
        var next = await StartAsync("next", reads: false);
        foreach (var box in boxes)
        {
            Assert.Equal(1, (await next.Get(BoxMessage.Kind, box).GetPackedAsync(Cancellation)).Require());
            _store[$"/boxes/{box}"] = after[box];
        }

        _log.FailAppends = 0;
        await StartAsync("another", reads: false);

        await UntilAsync(() => Task.FromResult(_log.Events.Count == 24 && _store.AreAllSent));
    }

    [Fact]
    public async Task AnEventIsAboutTheActorThatPublishesIt()
    {
        var node = await StartAsync("a", reads: false);
        await PackAsync(node, "crate", (1, null));

        await UntilAsync(() => Task.FromResult(_log.Events.Count == 1));

        Assert.Equal("crate", _log.Events[0].Key);
    }

    [Fact]
    public async Task AProjectionServedAsAnotherKindIsWorkedOutAgainWhileTheOldOneAnswers()
    {
        var node = await StartAsync("a");
        await PackAsync(node, "box", (1, "tea"), (2, "tea"));
        await CaughtUpAsync(node);
        var again = LabelMessage.Kind.As("labels-2");

        var other = await StartAsync("b", serve: each => each.Serve(again, _ => new Label()));
        await UntilAsync(async () => await other.CountUnreadAsync(again, Cancellation) == 0);

        Assert.Equal(3, (await other.Get(again, "tea").GetSumAsync(Cancellation)).Require());
        Assert.Equal(3, await SumAsync(other, "tea"));
        Assert.Throws<ArgumentException>(() => LabelMessage.Kind.As("Labels"));
    }

    [Fact]
    public async Task ToCatchUpWaitsForWhatAnActorSavedButHasNotPublished()
    {
        var node = await StartAsync("a");
        await CaughtUpAsync(node);
        _log.FailAppends = int.MaxValue;
        await PackAsync(node, "box", (5, "tea"));

        var caughtUp = node.CatchUpAsync(LabelMessage.Kind, node.Get(BoxMessage.Kind, "box"), Cancellation, ALongTime);
        (await node.CatchUpAsync(LabelMessage.Kind, Cancellation)).Require();
        await PassAsync();
        Assert.False(caughtUp.IsCompleted);

        _log.FailAppends = 0;
        await UntilAsync(() => Task.FromResult(caughtUp.IsCompleted));
        (await caughtUp).Require();
        Assert.Equal(5, await SumAsync(node, "tea"));
    }

    [Fact]
    public async Task AQuestionAfterAnActorIsAnsweredWithAllThatItPublishedOrNotAtAll()
    {
        var node = await StartAsync("a");
        await CaughtUpAsync(node);
        var box = node.Get(BoxMessage.Kind, "box");
        var tea = node.Get(LabelMessage.Kind, "tea");
        _log.FailAppends = int.MaxValue;
        await PackAsync(node, "box", (5, "tea"));

        var tooSoon = tea.GetSumAsync(Cancellation, TimeSpan.FromSeconds(2), after: box).AsTask();
        await UntilAsync(() => Task.FromResult(tooSoon.IsCompleted));
        Assert.IsType<AskOutcome<int>.TimedOut>(await tooSoon);
        Assert.Equal(0, (await tea.GetSumAsync(Cancellation)).Require());

        var sum = tea.GetSumAsync(Cancellation, ALongTime, after: box).AsTask();
        _log.FailAppends = 0;
        await UntilAsync(() => Task.FromResult(sum.IsCompleted));
        Assert.Equal(5, (await sum).Require());
    }

    [Fact]
    public async Task AQuestionAfterAnActorOfAProjectionThatNobodyServesIsNotAccepted()
    {
        var publisher = await StartAsync("a", reads: false);
        await PackAsync(publisher, "box", (5, "tea"));

        var outcome = await publisher.Get(LabelMessage.Kind, "tea").GetSumAsync(Cancellation, after: publisher.Get(BoxMessage.Kind, "box"));

        Assert.IsType<TellOutcome.Unreachable>(Assert.IsType<AskOutcome<int>.NotAccepted>(outcome).Reason);
    }

    [Fact]
    public async Task ToCatchUpWaitsForThoseThatArePublishedButNotYetHandled()
    {
        var isOpen = false;
        var node = await StartAsync("a", reads: false, serve: each => each.Serve(
            LabelMessage.Kind, _ => Volatile.Read(ref isOpen) ? new Label() : throw new InvalidOperationException("Not yet open.")));
        await PackAsync(node, "box", (5, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 1 && _store.AreAllSent));

        var caughtUp = node.CatchUpAsync(LabelMessage.Kind, node.Get(BoxMessage.Kind, "box"), Cancellation, ALongTime);
        await PassAsync();
        Assert.False(caughtUp.IsCompleted);

        Volatile.Write(ref isOpen, true);
        await UntilAsync(() => Task.FromResult(caughtUp.IsCompleted));
        Assert.IsType<CatchUpOutcome.CaughtUp>(await caughtUp);
        Assert.Equal(5, await SumAsync(node, "tea"));
    }

    [Fact]
    public async Task ToCatchUpEndsSoonThoughAnEventCannotBeHandled()
    {
        var node = await StartAsync("a");
        await PackAsync(node, "box", (1, "poison"));
        var started = _time.GetUtcNow();

        var caughtUp = node.CatchUpAsync(LabelMessage.Kind, node.Get(BoxMessage.Kind, "box"), Cancellation);
        await UntilAsync(() => Task.FromResult(caughtUp.IsCompleted));

        var outcome = Assert.IsType<CatchUpOutcome.Held>(await caughtUp);
        Assert.InRange(_time.GetUtcNow() - started, TimeSpan.Zero, TimeSpan.FromSeconds(5));
        Assert.Contains("it fails to handle one", Assert.Throws<InvalidOperationException>(outcome.Require).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ToCatchUpWithAKindThatNobodyServesEndsAtOnceUnlessItHasHandledAll()
    {
        var reader = await StartAsync("c");
        await PackAsync(reader, "box", (1, "tea"));
        await CaughtUpAsync(reader);
        await reader.DisposeAsync();
        var publisher = await StartAsync("a", reads: false);
        Assert.IsType<CatchUpOutcome.CaughtUp>(await publisher.CatchUpAsync(LabelMessage.Kind, Cancellation));
        await PackAsync(publisher, "box", (5, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 2 && _store.AreAllSent));

        // The clock stands still, so it does not end by its limit.
        var outcome = Assert.IsType<CatchUpOutcome.NotServed>(await publisher.CatchUpAsync(LabelMessage.Kind, Cancellation).WaitAsync(TimeSpan.FromSeconds(10), Cancellation));

        Assert.Contains("no node serves it", Assert.Throws<InvalidOperationException>(outcome.Require).Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Make("b", _log).CatchUpAsync(LabelMessage.Kind, Cancellation));
    }

    [Fact]
    public async Task WhatAnEventIsAboutAndWhenItWasPublishedAreTheSameHoweverLateAndOftenItIsRead()
    {
        var publisher = await StartAsync("a", reads: false);
        _log.FailAppends = int.MaxValue;
        var publishedAt = _time.GetUtcNow();
        await PackAsync(publisher, "box", (5, "tea"));
        await PassAsync();
        await publisher.DisposeAsync();
        _log.FailAppends = 0;

        // Another process publishes it, later, and it is read twice.
        var again = DayMessage.Kind.As("days-2");
        var node = await StartAsync("b", serve: each =>
        {
            each.Serve(DayMessage.Kind, _ => new Day());
            each.Serve(again, _ => new Day());
        });
        await UntilAsync(async () => _log.Events.Count == 1
            && await node.CountUnreadAsync(DayMessage.Kind, Cancellation) == 0
            && await node.CountUnreadAsync(again, Cancellation) == 0);

        Assert.NotEqual(publishedAt, _time.GetUtcNow());
        var expected = new DayState(5, "box", publishedAt);
        Assert.Equal(expected, (await node.Get(DayMessage.Kind, Day.NameOf(publishedAt)).GetDayAsync(Cancellation)).Require());
        Assert.Equal(expected, (await node.Get(again, Day.NameOf(publishedAt)).GetDayAsync(Cancellation)).Require());
    }

    [Fact]
    public void ALogThatKeepsAFinerTimeStillGivesKeysOfTheSameAsTheHandler()
    {
        var logged = new LoggedEvent(Number: 1, Key: "box", Json: [], PublishedAt: DateTimeOffset.UnixEpoch.AddTicks(12_345));

        Assert.Equal(DateTimeOffset.UnixEpoch.AddMilliseconds(1), logged.PublishedAt);
    }

    [Fact]
    public async Task AFixedPlacementGivesWhatIsKnownOfAnEventToo()
    {
        var kinds = new[] { BoxMessage.Kind.Name, DayMessage.Kind.Name }.ToDictionary(kind => kind, _ => (IReadOnlyList<string>)["a"], StringComparer.Ordinal);
        var options = new ActorNodeOptions { Name = "a", ActorFailed = (_, error) => _failed.Enqueue(error) };
        var node = new ActorNode(options, new RendezvousPlacement(kinds), _network, _time, _store, _log);
        _nodes.Add(node);
        node.Serve(BoxMessage.Kind, _ => new Box());
        node.Serve(DayMessage.Kind, _ => new Day());
        await node.StartAsync(Cancellation);
        var publishedAt = _time.GetUtcNow();

        await PackAsync(node, "box", (5, "tea"));
        await UntilAsync(async () => _log.Events.Count == 1 && await node.CountUnreadAsync(DayMessage.Kind, Cancellation) == 0);

        Assert.Equal(new DayState(5, "box", publishedAt), (await node.Get(DayMessage.Kind, Day.NameOf(publishedAt)).GetDayAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task ToCatchUpDoesNotWaitForWhatTheActorDoesLater()
    {
        var node = await StartAsync("a");
        await PackAsync(node, "box", (1, "tea"));
        await CaughtUpAsync(node);
        _log.FailAppends = int.MaxValue;
        await PackAsync(node, "box", (2, "tea"));
        var caughtUp = node.CatchUpAsync(LabelMessage.Kind, node.Get(BoxMessage.Kind, "box"), Cancellation, ALongTime);

        // There is one it does not wait for all the while, until it is done.
        var started = TimeProvider.System.GetTimestamp();
        for (var each = 0; !caughtUp.IsCompleted && TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10); each++)
        {
            await PackAsync(node, "box", (1, null));
            _log.FailAppends = each % 2 == 0 ? 0 : 1;
            await PassAsync(times: 1);
        }

        Assert.True(caughtUp.IsCompleted);
        (await caughtUp).Require();
        Assert.Equal(3, await SumAsync(node, "tea"));
    }

    [Fact]
    public async Task ToCatchUpGoesOnThoughTheLogStartsOver()
    {
        var publisher = await StartAsync("a", reads: false);
        await PackAsync(publisher, "box", (1, "tea"), (2, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 2));
        var isOpen = false;
        await StartAsync("b", reads: false, serve: each => each.Serve(
            LabelMessage.Kind, _ => Volatile.Read(ref isOpen) ? new Label() : throw new InvalidOperationException("Not yet open.")));
        var caughtUp = publisher.CatchUpAsync(LabelMessage.Kind, Cancellation, ALongTime);
        await PassAsync();
        Assert.False(caughtUp.IsCompleted);

        _log.StartOver();
        Volatile.Write(ref isOpen, true);

        await UntilAsync(() => Task.FromResult(caughtUp.IsCompleted));
        (await caughtUp).Require();
    }

    [Fact]
    public async Task ToCatchUpEndsWhenItIsStoppedAndNeedsAKindThatReadsTheStream()
    {
        var node = await StartAsync("a");
        _log.FailAppends = int.MaxValue;
        await PackAsync(node, "box", (5, "tea"));
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var caughtUp = node.CatchUpAsync(LabelMessage.Kind, node.Get(BoxMessage.Kind, "box"), stop.Token);

        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => caughtUp);
        await Assert.ThrowsAsync<ArgumentException>(() => node.CatchUpAsync(BoxMessage.Kind, Cancellation));
    }

    [Fact]
    public async Task AnEventThatCannotBeReadIsReportedAndNotSkipped()
    {
        var node = await StartAsync("a");
        await PackAsync(node, "box", (1, "tea"));
        await CaughtUpAsync(node);

        _log.Add("box", """{"Lost":{"count":1}}"""u8.ToArray());
        await PackAsync(node, "box", (2, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 3));

        await UntilAsync(() => Task.FromResult(_failed.Any(error => error is MessageStuckException && error.Message.Contains("Event 2 of 'box-events'", StringComparison.Ordinal))));
        Assert.Equal(1, await SumAsync(node, "tea"));
        Assert.Equal(2UL, await node.CountUnreadAsync(LabelMessage.Kind, Cancellation));
    }

    [Fact]
    public async Task AnEventWhoseHandlerFailsIsGivenAgainAndReported()
    {
        var publisher = await StartAsync("a", reads: false);
        await PackAsync(publisher, "box", (1, "poison"), (2, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 2));
        var node = await StartAsync("b");

        await UntilAsync(() => Task.FromResult(_failed.OfType<MessageStuckException>().Any()), TimeSpan.FromSeconds(10));

        // Those for others in the same page are handled, and none of the next page.
        await UntilAsync(async () => await SumAsync(node, "tea") == 2);
        Assert.NotEqual(0UL, await node.CountUnreadAsync(LabelMessage.Kind, Cancellation));
    }

    [Fact]
    public async Task AReadingThatBreaksOffGoesOnWhereItWas()
    {
        var node = await StartAsync("a");
        _log.BreakAfter = 2;

        await PackAsync(node, "box", (1, "tea"), (2, "tea"), (3, "tea"), (4, "tea"));

        await CaughtUpAsync(node);
        Assert.Equal(10, await SumAsync(node, "tea"));
    }

    [Fact]
    public async Task ALogThatStartsOverIsReadFromItsStart()
    {
        var node = await StartAsync("a");
        await PackAsync(node, "box", (10, "tea"), (20, "tea"));
        await CaughtUpAsync(node);
        await node.DisposeAsync();
        _log.StartOver();
        var publisher = await StartAsync("b", reads: false);
        await PackAsync(publisher, "box", (40, "tea"));
        await UntilAsync(() => Task.FromResult(_log.Events.Count == 1));

        var other = await StartAsync("c");
        await CaughtUpAsync(other);

        Assert.Equal(70, await SumAsync(other, "tea"));
        Assert.Equal(3, await AlarmsAsync(other));
    }

    [Fact]
    public void ANodeWithNoLogCannotPublishOrRead()
    {
        var node = Make("a", events: null);
        Assert.Throws<InvalidOperationException>(() => node.Serve(LabelMessage.Kind, _ => new Label()));
        Assert.Throws<InvalidOperationException>(() => node.Serve(BoxMessage.Kind, _ => new Box()));
    }

    [Fact]
    public async Task AnActorCannotPublishAboutWhatItsKeyIsNot()
    {
        var node = await StartAsync("a", reads: false, serve: served => served.Serve(StrangerMessage.Kind, _ => new Stranger()));

        Assert.IsType<DeliveryOutcome.Failed>(await node.Get(StrangerMessage.Kind, 7).DeliverAsync(new Pack(1, "tea"), null, null, Cancellation));

        Assert.Empty(_log.Events);
        Assert.Null(_store["/strangers/7"]);
    }

    [Fact]
    public async Task AnActorThatIsGivenEventsCannotBeServedWithoutItsClass()
    {
        var node = Make("a", _log);

        Assert.Throws<ArgumentException>(() => node.Serve(LabelMessage.Kind, _ => (IActorRole<LabelMessage>)new Label()));
        Assert.Throws<ArgumentException>(() => node.Serve(Bell.Kind, _ => (IActorRole<NoMessages>)new Bell(() => { })));

        node.Serve(AlarmMessage.Kind, _ => (IActorRole<AlarmMessage>)new Alarm());
        await node.StartAsync(Cancellation);
        Assert.IsType<AskOutcome<int>.NotAccepted>(await node.Get(AlarmMessage.Kind, "all").GetAlarmsAsync(Cancellation));
        Assert.Contains("reacts to events", Assert.Single(_failed).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEventCannotBeSetAside()
    {
        var node = Make("a", _log);

        Assert.Throws<ArgumentException>(() => node.Serve(LabelMessage.Kind, _ => new Label(), new SpawnOptions { SetAsideAfter = 3 }));
    }

    private static async Task<int> SumAsync(ActorNode node, string label) => (await node.Get(LabelMessage.Kind, label).GetSumAsync(Cancellation)).Require();

    private static async Task<int> AlarmsAsync(ActorNode node) => (await node.Get(AlarmMessage.Kind, "all").GetAlarmsAsync(Cancellation)).Require();

    private static async Task PackAsync(ActorNode node, string box, params (int Count, string? Label)[] packed)
    {
        foreach (var (count, label) in packed)
        {
            // Given again as a sender would, as it fails while the box moves to another node.
            var id = new CommandId(Guid.NewGuid().ToString(), 1);
            while (await node.Get(BoxMessage.Kind, box).DeliverAsync(new Pack(count, label), null, id, Cancellation) is not DeliveryOutcome.Handled)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, Cancellation);
            }
        }
    }

    /// <summary>Gives what goes on some time.</summary>
    private async Task PassAsync(int times = 30)
    {
        for (var each = 0; each < times; each++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(20));
            await Task.Delay(TimeSpan.FromMilliseconds(2), TimeProvider.System, Cancellation);
        }
    }

    /// <summary>Gives what goes on the time until then, however long a busy computer takes over it, as that always ends.</summary>
    private async Task PassUntilAsync(DateTimeOffset end)
    {
        while (_time.GetUtcNow() <= end)
        {
            await StepAsync(TimeSpan.FromMilliseconds(100));
        }
    }

    private async Task StepAsync(TimeSpan step)
    {
        _time.Advance(step);
        await Task.Delay(TimeSpan.FromMilliseconds(3), TimeProvider.System, Cancellation);
    }

    /// <summary>Waits until all boxes' events are published, and given.</summary>
    private Task CaughtUpAsync(ActorNode node) => UntilAsync(async () =>
        _store.AreAllSent
        && await node.CountUnreadAsync(LabelMessage.Kind, Cancellation) == 0
        && await node.CountUnreadAsync(AlarmMessage.Kind, Cancellation) == 0);

    private ActorNode Make(string name, IEventLog? events)
    {
        var options = new ActorNodeOptions { Name = name, ActorFailed = (_, error) => _failed.Enqueue(error) };
        var node = new ActorNode(options, new ActorBackend(_network, _store, events), _time);
        _nodes.Add(node);
        return node;
    }

    private async Task<ActorNode> StartAsync(string name, bool reads = true, Action<ActorNode>? serve = null)
    {
        var node = Make(name, _log);
        node.Serve(BoxMessage.Kind, _ => new Box(), _boxOptions);
        node.Serve(ShelfMessage.Kind, _ => new Shelf());
        if (reads)
        {
            node.Serve(LabelMessage.Kind, _ => new Label());
            node.Serve(AlarmMessage.Kind, _ => new Alarm());
        }

        serve?.Invoke(node);
        await node.StartAsync(Cancellation);
        return node;
    }

    private async Task UntilAsync(Func<Task<bool>> isDone, TimeSpan? step = null)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await isDone())
        {
            Assert.True(
                TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(30),
                $"tea: {_store["/labels/tea"]}, read: {_store["/=readers/labels"]}, {_store["/=readers/alarms"]}, events: {_log.Events.Count}, failed: {string.Join(", ", _failed.Select(error => error.Message))}");
            await StepAsync(step ?? TimeSpan.FromMilliseconds(100));
        }
    }
}
