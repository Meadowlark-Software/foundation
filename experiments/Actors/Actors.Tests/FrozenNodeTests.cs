using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A process that freezes while another takes its name, and then goes on where it was.</summary>
public sealed class FrozenNodeTests : IAsyncDisposable
{
    private const string Front = "front";
    private const string Back = "back";

    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["carts"] = [Front], ["stores"] = [Back] });

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));

    // The clock of the process that freezes, which stands still meanwhile.
    private readonly FakeTimeProvider _frozenTime = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly FreezingTransport _transport;
    private readonly List<ActorNode> _nodes = [];
    private int _replaced;
    private ulong _tidied;

    public FrozenNodeTests()
    {
        _transport = new FreezingTransport(_network);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        _transport.Thaw();
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Fact]
    public async Task WhatItWasSendingIsNotHandledAgainAndItStops()
    {
        var back = await StartAsync(Back, _network);
        var frozen = await StartAsync(Front, _transport, _frozenTime);
        _transport.Freeze();
        _ = await frozen.Get(CartMessage.Kind, "a").DeliverAsync(new PutIn(3), null, null, Cancellation);
        _ = await frozen.Get(CartMessage.Kind, "a").DeliverAsync(new MoveTo("shelf"), null, null, Cancellation);
        await UntilAsync(() => _transport.Held == 1);
        await _transport.GoDeafAsync();

        // Another takes the name, finishes the work, and the receiver forgets the sender.
        var other = await StartAsync(Front, _network);
        await UntilAsync(() => CountOnShelf() == 3);
        await UntilAsync(
            () =>
            {
                _ = back.Get(ShelfMessage.Kind, "shelf").DeliverAsync(new PutIn(0), null, new CommandId("tidy", ++_tidied), Cancellation).AsTask();
                return _store["/stores/shelf"]?.Contains("/carts/a@", StringComparison.Ordinal) is false;
            },
            step: TimeSpan.FromSeconds(20));
        Assert.Equal(0, _replaced);

        _transport.Thaw();
        _frozenTime.SetUtcNow(_time.GetUtcNow());
        await UntilAsync(() => _replaced == 1);
        await frozen.DisposeAsync();

        Assert.Equal(3, CountOnShelf());
        Assert.Equal(0, (await other.Get(CartMessage.Kind, "a").CountAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task ItDoesNotKeepAnotherFromTakingItsNameByNotAnswering()
    {
        IAsyncDisposable? listening = null;
        listening = await _network.ListenAsync(
            Back,
            async _ =>
            {
                await listening!.DisposeAsync(); // Not null, as it is set before anything is received.
                await Task.Delay(Timeout.InfiniteTimeSpan, TimeProvider.System, Cancellation);
                return [];
            },
            Cancellation);

        var starting = StartAsync(Back, _network);
        await UntilAsync(() => starting.IsCompleted);

        Assert.IsType<DeliveryOutcome.Handled>(await (await starting).Get(ShelfMessage.Kind, "shelf").DeliverAsync(new PutIn(1), null, null, Cancellation));
    }

    [Fact]
    public async Task ItStopsThoughItsActorsCannotSave()
    {
        var node = await StartAsync(Back, _network);
        await GiveAsync(_time.GetUtcNow().ToUnixTimeMilliseconds(), wait: 5_000);
        await _network.RequestAsync(
            Back,
            """{"kind":"stores","key":"shelf","finished":{"source":"s","number":1,"waitMs":5000} }"""u8.ToArray(),
            Cancellation);

        // Now it has something to forget, which it saves as it stops.
        _time.Advance(TimeSpan.FromMinutes(2));
        _store.FailSavesOf = "/stores/shelf";

        await node.DisposeAsync();

        Assert.Empty(_store.Claims);
    }

    [Fact]
    public async Task OnceItGoesOnItHandlesNothingItIsSent()
    {
        await StartAsync(Back, _network, _frozenTime);
        await StartAsync(Back, new InMemoryNetwork());

        _frozenTime.Advance(TimeSpan.FromMinutes(1));

        Assert.DoesNotContain("Handled", await GiveAsync(_frozenTime.GetUtcNow().ToUnixTimeMilliseconds(), wait: 5_000), StringComparison.Ordinal);
        Assert.Null(_store["/stores/shelf"]);
    }

    [Fact]
    public async Task ACopyOfAMessageThatComesLateIsNotHandledAndOneInTimeIs()
    {
        await StartAsync(Back, _network);
        var now = _time.GetUtcNow().ToUnixTimeMilliseconds();

        Assert.Contains("TimedOut", await GiveAsync(now - 31_000, wait: 5_000), StringComparison.Ordinal);
        Assert.Null(_store["/stores/shelf"]);

        // Its sender waits twice as long as that for an answer, so it is still waiting.
        Assert.Contains("Handled", await GiveAsync(now - 31_000, wait: 16_000), StringComparison.Ordinal);

        // It is known by now, however late.
        Assert.Contains("Handled", await GiveAsync(now - 90_000, wait: 5_000), StringComparison.Ordinal);
        Assert.Contains("\"count\":2", _store["/stores/shelf"], StringComparison.Ordinal);
    }

    private int CountOnShelf() => _store["/stores/shelf"] is not { } saved
        ? 0
        : System.Text.Json.JsonElement.Parse(saved).GetProperty("state").GetProperty("count").GetInt32();

    private async Task<string> GiveAsync(long sentAt, int wait) => System.Text.Encoding.UTF8.GetString(await _network.RequestAsync(
        Back,
        System.Text.Encoding.UTF8.GetBytes(
            $$$"""{"kind":"stores","key":"shelf","confirm":"Handled","waitMs":{{{wait}}},"source":"s","number":1,"sentAt":{{{sentAt}}},"message":{"PutIn":{"count":2} } }"""),
        Cancellation) ?? []);

    private async Task<ActorNode> StartAsync(string name, IActorTransport transport, TimeProvider? time = null)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, Replaced = () => Interlocked.Increment(ref _replaced), ActorFailed = Ignored.Failure }, Placement, transport, time ?? _time, _store);
        _nodes.Add(node);
        node.Serve(CartMessage.Kind, _ => new Cart(node));
        node.Serve(ShelfMessage.Kind, _ => new Shelf());
        await node.StartAsync(Cancellation);
        return node;
    }

    private async Task UntilAsync(Func<bool> isDone, TimeSpan? step = null)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"Cart: {_store["/carts/a"]}, shelf: {_store["/stores/shelf"]}, replaced: {_replaced}");
            _time.Advance(step ?? TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }
}
