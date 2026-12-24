using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Nodes that find each other in the store, whose actors move as nodes come and go.</summary>
public sealed class MovingTests : IAsyncDisposable
{
    private static readonly string[] Keys = [.. Enumerable.Range(0, 20).Select(each => $"c{each}")];

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));

    // The clock of a process that freezes, which stands still.
    private readonly FakeTimeProvider _frozenTime = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly ConcurrentDictionary<string, string> _homes = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _replaced = new();
    private readonly ConcurrentQueue<int> _woken = new();
    private readonly ConcurrentQueue<Exception> _failed = new();
    private readonly List<ActorNode> _nodes = [];
    private int _rounds;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        _store.AreClaimsDown = false;
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Fact]
    public async Task ANodeThatComesTakesItsShareAndOneThatStopsGivesItsOwnBack()
    {
        var a = await StartAsync("a");
        await PutInAllAsync(a);
        Assert.Equal(["a"], _homes.Values.Distinct());

        var b = await StartAsync("b");
        await PutInAllAsync(a);
        Assert.Equal(["a", "b"], _homes.Values.Distinct().Order(StringComparer.Ordinal));
        await PutInAllAsync(b);

        // At once, without any clock moving.
        await a.DisposeAsync();
        await PutInAllAsync(b);

        Assert.Equal(["b"], _homes.Values.Distinct());
        Assert.All(Keys, key => Assert.Contains("\"count\":4", _store[$"/carts/{key}"], StringComparison.Ordinal));
        Assert.Empty(_replaced);
    }

    [Fact]
    public async Task ANewBuildTakesAllActorsWhicheverOfTheOldOnesComeOrGo()
    {
        var old = await StartAsync("old-1", build: "1");
        await StartAsync("old-2", build: "1");
        await PutInUntilAtAsync(old, "old-1", "old-2");

        var first = await StartAsync("new-1", build: "2");
        await PutInUntilAtAsync(old, "new-1");

        // As when the old version is given another copy before it is gone.
        await StartAsync("old-3", build: "1");
        await StartAsync("new-2", build: "2");
        await PutInUntilAtAsync(old, "new-1", "new-2");

        await old.DisposeAsync();
        await PutInAllAsync(first);
        Assert.Equal(["new-1", "new-2"], _homes.Values.Distinct().Order(StringComparer.Ordinal));
        Assert.All(Keys, key => Assert.Contains($"\"count\":{_rounds}", _store[$"/carts/{key}"], StringComparison.Ordinal));
        Assert.Empty(_replaced);
    }

    [Fact]
    public async Task AKindThatTheNewBuildDoesNotServeStaysWithTheOldOne()
    {
        var old = await StartAsync("old", build: "1");
        await StartAsync("new", build: "2", hasShelf: false);

        await PutInUntilAtAsync(old, "new");
        await DeliverAsync(old, "c0", new MoveTo("shelf"));

        await UntilAsync(() => CountOnShelf() > 0);
    }

    [Fact]
    public async Task ANodeThatIsSilentLosesItsActorsToOneThatFinishesWhatTheyHadToDo()
    {
        var transport = new FreezingTransport(_network);
        var frozen = await StartAsync("a", transport, _frozenTime, hasShelf: false);
        await PutInAllAsync(frozen);
        foreach (var key in Keys)
        {
            _ = await frozen.Get(CartMessage.Kind, key).DeliverAsync(new MoveTo("shelf"), null, null, Cancellation);
        }

        // Nobody serves the shelf yet, so all of it is still to be sent.
        Assert.Equal(0, CountOnShelf());
        await transport.GoDeafAsync();
        var b = await StartAsync("b");
        Assert.Equal(["a", "b"], _store.Claims.Order(StringComparer.Ordinal));

        await UntilAsync(() => CountOnShelf() == Keys.Length);
        Assert.Equal(["b"], _store.Claims);
        await PutInAllAsync(b);
        Assert.Equal(["b"], _homes.Values.Distinct());

        // It goes on where it was, and finds that it is not a node any more.
        _frozenTime.SetUtcNow(_time.GetUtcNow());
        await UntilAsync(() => _replaced.Contains("a"));
        await frozen.DisposeAsync();

        await UntilAsync(() => !_store.Marked.Any(), TimeSpan.FromMinutes(1));
        Assert.Equal(Keys.Length, CountOnShelf());
        Assert.Equal(["a"], _replaced);
    }

    [Fact]
    public async Task NobodyIsTakenOffForAnOutageOfTheStoreOrALostAnswer()
    {
        var a = await StartAsync("a");
        await StartAsync("b");
        await PassAsync(30);

        _store.AreClaimsDown = true;
        await PassAsync(60);
        _store.AreClaimsDown = false;
        await PassAsync(30);
        _store.LoseNextRenewal = true;
        await PassAsync(60);

        Assert.Equal(["a", "b"], _store.Claims.Order(StringComparer.Ordinal));
        Assert.Empty(_replaced);
        await PutInAllAsync(a);
        Assert.Equal(2, _homes.Values.Distinct().Count());
    }

    [Fact]
    public async Task AMessageFollowsAnActorItsSenderHasNotSeenMove()
    {
        var client = await StartAsync("client", serves: false);
        await StartAsync("a");
        await PutInAllAsync(client);
        _network.LoseSendsTo = "client";

        await StartAsync("b");
        await PutInAllAsync(client);

        Assert.Equal(2, _homes.Values.Distinct().Count());
        Assert.All(Keys, key => Assert.Contains("\"count\":2", _store[$"/carts/{key}"], StringComparison.Ordinal));
        _network.LoseSendsTo = null;
        Assert.Equal(2, (await client.Get(CartMessage.Kind, "c0").CountAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task ANewOwnerDoesNotGoOnAnsweringFromBeforeWhatTheOldOneSavedLast()
    {
        var a = await StartAsync("a");
        foreach (var key in Keys)
        {
            _ = await a.Get(TallyMessage.Kind, key).DeliverAsync(new Add(1), null, null, Cancellation);
        }

        // It does not hear at once of the new one, which has read the state of those that are its own now.
        _network.LoseSendsTo = "a";
        var b = await StartAsync("b");
        foreach (var key in Keys)
        {
            Assert.Equal(1, (await b.Get(TallyMessage.Kind, key).GetTallyAsync(Cancellation)).Require());
        }

        foreach (var key in Keys)
        {
            Assert.IsType<DeliveryOutcome.Handled>(await a.Get(TallyMessage.Kind, key).DeliverAsync(new Add(1), null, null, Cancellation));
        }

        await PassAsync(10);
        foreach (var key in Keys)
        {
            await UntilAsync(async () => await b.Get(TallyMessage.Kind, key).GetTallyAsync(Cancellation) is AskOutcome<int>.Replied { Value: 2 });
        }
    }

    [Fact]
    public async Task AReminderMovesWithItsActor()
    {
        var a = await StartAsync("a");
        foreach (var each in Enumerable.Range(1, 10))
        {
            _ = await a.Get(TallyMessage.Kind, $"t{each}").DeliverAsync(new AddIn(each, 60, ThenFail: false), null, null, Cancellation);
        }

        await StartAsync("b");
        await PassAsync(30);
        await a.DisposeAsync();
        Assert.Empty(_woken);

        await UntilAsync(() => _woken.Count == 10, TimeSpan.FromMinutes(1));
        await PassAsync(120);
        Assert.Equal(10, _woken.Count);
        Assert.All(Enumerable.Range(1, 10), each => Assert.Contains($"\"total\":{each}", _store[$"/tallies/t{each}"], StringComparison.Ordinal));
    }

    [Fact]
    public async Task WhatWaitsToBeSentAgainIsSentAtOnceWhenANodeComes()
    {
        var a = await StartAsync("a", hasShelf: false);
        await PutInAllAsync(a);
        foreach (var key in Keys)
        {
            _ = await a.Get(CartMessage.Kind, key).DeliverAsync(new MoveTo("shelf"), null, null, Cancellation);
        }

        // By then it tries every 30 seconds.
        await PassAsync(100);
        await UntilAsync(() => !_failed.IsEmpty);
        await StartAsync("b");

        await UntilAsync(() => CountOnShelf() == Keys.Length, TimeSpan.Zero);

        // The one that had those that moved does not go on for them.
        await PassAsync(120, step: 5);
        Assert.Equal(Keys.Length, CountOnShelf());
        Assert.All(_failed, error => Assert.Contains("no node serves 'stores'", Assert.IsType<MessageStuckException>(error).Message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnActorThatComesBackIsAsItWasWhereItWent()
    {
        var a = await StartAsync("a");
        await PutInAllAsync(a);
        var b = await StartAsync("b");
        await PutInAllAsync(a);
        await b.DisposeAsync();

        foreach (var key in Keys)
        {
            // It may not have seen the other go yet.
            int? count = null;
            await UntilAsync(async () => (count = await a.Get(CartMessage.Kind, key).CountAsync(Cancellation) is AskOutcome<int>.Replied { Value: var known } ? known : null) is not null);
            Assert.Equal(2, count);
        }
    }

    [Fact]
    public async Task AReminderIsGivenOnlyWhereItsActorIs()
    {
        var a = await StartAsync("a");
        foreach (var each in Enumerable.Range(1, 10))
        {
            _ = await a.Get(TallyMessage.Kind, $"t{each}").DeliverAsync(new AddIn(each, 2, ThenFail: false), null, null, Cancellation);
        }

        await StartAsync("b");
        await PassAsync(150, step: 5);

        Assert.Equal(10, _woken.Count);
        Assert.Empty(_failed);
    }

    [Fact]
    public async Task OneThatDidNotLookForAWhileDoesNotSayThatAnotherWasSilent()
    {
        // The first one's clock stands still, so it never says again that it runs.
        await StartAsync("a", time: _frozenTime);
        await StartAsync("b");
        await PassAsync(6);

        // As if the second was frozen itself.
        await PassAsync(1, step: 60);
        await Task.Delay(TimeSpan.FromMilliseconds(100), TimeProvider.System, Cancellation);
        Assert.Contains("a", _store.Claims);

        await UntilAsync(() => _store.Claims.SequenceEqual(["b"]));
    }

    [Fact]
    public async Task AnActorNoNodeServesIsUnreachable()
    {
        var client = await StartAsync("client", serves: false);

        Assert.IsType<TellOutcome.Unreachable>(client.Get(CartMessage.Kind, "c0").Tell(new PutIn(1)));
        Assert.IsType<TellOutcome.Unreachable>(await client.Get(CartMessage.Kind, "c0").TellAsync(new PutIn(1), Cancellation));
        Assert.IsType<DeliveryOutcome.NotAccepted>(await client.Get(CartMessage.Kind, "c0").DeliverAsync(new PutIn(1), null, null, Cancellation));
    }

    private int CountOnShelf() => _store["/stores/shelf"] is not { } saved
        ? 0
        : System.Text.Json.JsonElement.Parse(saved).GetProperty("state").GetProperty("count").GetInt32();

    // A node has the actors it had until it hears of the new one, a moment after that has started.
    private Task PutInUntilAtAsync(ActorNode from, params string[] nodes) => UntilAsync(
        async () =>
        {
            await PutInAllAsync(from);
            return _homes.Values.Distinct().Order(StringComparer.Ordinal).SequenceEqual(nodes);
        },
        TimeSpan.Zero);

    private async Task PutInAllAsync(ActorNode from)
    {
        _rounds++;
        foreach (var key in Keys)
        {
            await DeliverAsync(from, key, new PutIn(1));
        }
    }

    private static async Task DeliverAsync(ActorNode from, string key, CartMessage message)
    {
        // An actor that is moving may fail to save, and is then given it again, as by Send.
        var command = new CommandId($"test-{Guid.NewGuid()}", 1);
        DeliveryOutcome? outcome = null;
        for (var tries = 0; outcome is not DeliveryOutcome.Handled && tries < 200; tries++)
        {
            // Send waits between tries too, as the nodes may not all have seen the change yet.
            await Task.Delay(TimeSpan.FromMilliseconds(tries == 0 ? 0 : 5), TimeProvider.System, Cancellation);
            outcome = await from.Get(CartMessage.Kind, key).DeliverAsync(message, null, command, Cancellation);
        }

        Assert.IsType<DeliveryOutcome.Handled>(outcome);
    }

    private async Task<ActorNode> StartAsync(string name, IActorTransport? transport = null, TimeProvider? time = null, bool serves = true, bool hasShelf = true, string? build = null)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, Build = build, Replaced = () => _replaced.Enqueue(name), ActorFailed = (_, error) => _failed.Enqueue(error) }, new ActorBackend(transport ?? _network, _store), time ?? _time);
        _nodes.Add(node);
        if (serves)
        {
            node.Serve(CartMessage.Kind, key => new Cart(() => _homes[key] = name));
            node.Serve(TallyMessage.Kind, _ => new Tally(() => Task.CompletedTask, _ => _woken.Enqueue(1)));
        }

        if (serves && hasShelf)
        {
            node.Serve(ShelfMessage.Kind, _ => new Shelf());
        }

        await node.StartAsync(Cancellation);
        return node;
    }

    private async Task PassAsync(int times, int step = 1)
    {
        for (var time = 0; time < times; time++)
        {
            _time.Advance(TimeSpan.FromSeconds(step));
            await Task.Delay(TimeSpan.FromMilliseconds(2), TimeProvider.System, Cancellation);
        }
    }

    private Task UntilAsync(Func<bool> isDone, TimeSpan? step = null) => UntilAsync(() => Task.FromResult(isDone()), step);

    private async Task UntilAsync(Func<Task<bool>> isDone, TimeSpan? step = null)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await isDone())
        {
            Assert.True(
                TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10),
                $"shelf: {_store["/stores/shelf"]}, claims: {string.Join(", ", _store.Claims)}, marked: {string.Join(", ", _store.Marked)}, replaced: {string.Join(", ", _replaced)}, woken: {_woken.Count}");
            _time.Advance(step ?? TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }
}
