using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>States that are deleted, and the marks by which a starting node finds unfinished work.</summary>
public sealed class CleanUpTests : IAsyncDisposable
{
    private const string Name = "here";

    private readonly FakeTimeProvider _time = new();
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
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
    public async Task AnActorBackToItsFirstStateIsDeletedOnceNothingIsLeftToRemember()
    {
        var node = await StartAsync();
        await PutAsync(node, "a", 3);
        await PutAsync(node, "a", -3);

        Assert.Null(_store["/carts/a"]);
        await PutAsync(node, "a", 2);
        Assert.Contains("\"count\":2", _store["/carts/a"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActorThatSentIsDeletedWhenItStopsAndItsReceiverKeepsWhatItGot()
    {
        var node = await StartAsync();
        await PutAsync(node, "a", 3);
        _ = await node.Get(CartMessage.Kind, "a").DeliverAsync(new MoveTo("b"), null, null, Cancellation);
        await UntilAsync(() => _store["/carts/b"] is not null && _store["/carts/a"]?.Contains("\"unsent\":[]", StringComparison.Ordinal) is true);

        await UntilAsync(() => _store["/carts/a"] is null && !_store.Marked.Any());

        Assert.Contains("\"count\":3", _store["/carts/b"], StringComparison.Ordinal);

        // Under a new source, so that the receiver does not take it for the first again.
        await PutAsync(node, "a", 4);
        _ = await node.Get(CartMessage.Kind, "a").DeliverAsync(new MoveTo("b"), null, null, Cancellation);
        await UntilAsync(() => _store["/carts/b"]?.Contains("\"count\":7", StringComparison.Ordinal) is true);
    }

    [Fact]
    public async Task AnActorThatRemembersACommandIsNotDeleted()
    {
        var node = await StartAsync();
        await PutAsync(node, "a", 3, new CommandId("shelf", 1));
        await PutAsync(node, "a", -3, new CommandId("shelf", 2));
        await node.DisposeAsync();

        node = await StartAsync();
        await PutAsync(node, "a", -3, new CommandId("shelf", 2));

        Assert.Equal(0, (await node.Get(CartMessage.Kind, "a").CountAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AnActorIsMarkedBeforeItsMessageIsSavedAndNotWhenItSendsNone()
    {
        var node = await StartAsync();
        await PutAsync(node, "a", 3);
        Assert.Empty(_store.Marked);
        _store.FailSavesOf = "/carts/a";

        _ = await node.Get(CartMessage.Kind, "a").DeliverAsync(new MoveTo("b"), null, null, Cancellation);

        Assert.Equal(["/carts/a"], _store.Marked);
    }

    [Fact]
    public async Task AMarkThatACrashLeftForNothingGoes()
    {
        var node = await StartAsync();
        await _store.MarkAsync(node.Get(CartMessage.Kind, "a").Path);
        await node.DisposeAsync();

        await StartAsync();

        await UntilAsync(() => !_store.Marked.Any());
        Assert.Null(_store["/carts/a"]);
    }

    private static async Task PutAsync(ActorNode node, string cart, int count, CommandId? command = null) => Assert.IsType<DeliveryOutcome.Handled>(
        await node.Get(CartMessage.Kind, cart).DeliverAsync(new PutIn(count), null, command, Cancellation));

    private async Task<ActorNode> StartAsync()
    {
        var node = new ActorNode(
            new ActorNodeOptions { Name = Name, ActorFailed = Ignored.Failure },
            new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["carts"] = [Name] }),
            _network,
            _time,
            _store);
        _node = node;
        node.Serve(CartMessage.Kind, _ => new Cart(node));
        await node.StartAsync(Cancellation);
        return node;
    }

    private async Task UntilAsync(Func<bool> isDone)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"a: {_store["/carts/a"]}, marked: {string.Join(", ", _store.Marked)}");
            _time.Advance(TimeSpan.FromMinutes(1));
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }
}
