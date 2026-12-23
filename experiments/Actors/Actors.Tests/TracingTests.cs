using System.Collections.Concurrent;
using System.Diagnostics;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>That one trace holds all that comes of a message.</summary>
public sealed class TracingTests : IAsyncDisposable
{
    private readonly ActivitySource _source = new("test");
    private readonly ConcurrentQueue<Activity> _spans = new();
    private readonly ActivityListener _listener;
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly List<ActorNode> _nodes = [];
    private readonly ConcurrentBag<ActivityTraceId> _mine = [];
    private readonly string _key = $"k{Guid.NewGuid():N}";
    private bool _isBurning;

    public TracingTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "test" or "Meadowlark.Foundation.Actors",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _spans.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }

        _listener.Dispose();
        _source.Dispose();
    }

    [Fact]
    public async Task ASendAndItsLaterReplyAreInTheTraceOfWhatCausedThem()
    {
        var node = await StartAsync();
        var diner = node.Get(DinerMessage.Kind, "d");
        var kitchen = node.Get(KitchenMessage.Kind, "k");
        var dining = Root("dining");
        _ = await diner.DeliverAsync(new Dine("soup"), null, null, Cancellation);
        dining.Stop();
        await UntilAsync(() => _store["/diners/d"]?.Contains("\"awaited\":[{", StringComparison.Ordinal) is true);
        var serving = Root("serving");
        _ = await kitchen.DeliverAsync(new Serve(), null, null, Cancellation);
        serving.Stop();
        await UntilAsync(() => Named("diners reply").Any());

        Assert.Equal("diners Dine", ParentOf(Assert.Single(Named("kitchens receive"), span => span.TraceId == dining.TraceId))?.DisplayName);
        Assert.Equal("kitchens receive", ParentOf(Assert.Single(Named("kitchens Cook")))?.DisplayName);
        Assert.Equal("/kitchens/k", Assert.Single(Named("kitchens Cook")).GetTagItem("actor.path"));

        // Serving is what the reply comes of.
        Assert.Equal(serving.TraceId, Assert.Single(Named("diners reply")).TraceId);
    }

    [Fact]
    public async Task AMessageOfNoTraceIsNotInThatOfTheOneBefore()
    {
        var node = await StartAsync();
        var kitchen = node.Get(KitchenMessage.Kind, _key);
        var first = Root("first");
        _ = await kitchen.DeliverAsync(new Serve(), null, null, Cancellation);
        first.Stop();
        Activity.Current = null;

        _ = await kitchen.DeliverAsync(new Cook("soup"), null, null, Cancellation);

        await UntilAsync(() => Named("kitchens Cook").Any());
        Assert.Equal(first.TraceId, Assert.Single(Named("kitchens Serve")).TraceId);
        var other = Assert.Single(Named("kitchens Cook"));
        Assert.NotEqual(first.TraceId, other.TraceId);
        Assert.Null(other.ParentId);
    }

    [Fact]
    public async Task AMessageOfNoTraceIsNotInThatOfOneItWaitedBehind()
    {
        var node = await StartAsync();
        var cart = node.Get(CartMessage.Kind, "a");
        _store.FailSavesOf = $"/carts/{_key}";
        var first = Root("first");
        _ = await cart.DeliverAsync(new MoveTo(_key), null, null, Cancellation);
        first.Stop();
        Activity.Current = null;
        _ = await cart.DeliverAsync(new MoveTo(_key), null, null, Cancellation);

        _store.FailSavesOf = null;
        await UntilAsync(() => _store["/carts/a"]?.Contains("\"unsent\":[]", StringComparison.Ordinal) is true);

        Assert.Contains(_spans, span => span.DisplayName == "carts PutIn" && span.TraceId == first.TraceId);
        Assert.Contains(_spans, span => span.DisplayName == "carts PutIn" && span.TraceId != first.TraceId && span.GetTagItem("actor.path") as string == $"/carts/{_key}");
    }

    [Fact]
    public async Task AHandlerThatFailsSaysSoInItsSpan()
    {
        var node = await StartAsync();
        _isBurning = true;

        _ = await node.Get(KitchenMessage.Kind, _key).DeliverAsync(new Cook("soup"), null, null, Cancellation);

        await UntilAsync(() => Named("kitchens Cook").Any());
        var span = Assert.Single(Named("kitchens Cook"));
        Assert.Equal((ActivityStatusCode.Error, "The kitchen is on fire."), (span.Status, span.StatusDescription));
    }

    // Other tests run meanwhile, and their actors have spans too.
    private IEnumerable<Activity> Named(string name) => _spans.Where(span =>
        span.DisplayName == name && (_mine.Contains(span.TraceId) || span.GetTagItem("actor.path") as string == $"/kitchens/{_key}"));

    private Activity? ParentOf(Activity span) => _spans.FirstOrDefault(each => each.SpanId == span.ParentSpanId);

    private Activity Root(string name)
    {
        Activity.Current = null;
        var root = _source.StartActivity(name) ?? throw new InvalidOperationException("Nothing listens.");
        _mine.Add(root.TraceId);
        return root;
    }

    private async Task<ActorNode> StartAsync()
    {
        var placement = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["diners"] = ["front"], ["kitchens"] = ["back"], ["carts"] = ["front"] });
        foreach (var name in new[] { "back", "front" })
        {
            var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, placement, _network, TimeProvider.System, _store);
            _nodes.Add(node);
            node.Serve(DinerMessage.Kind, _ => new Diner(node));
            node.Serve(CartMessage.Kind, _ => new Cart(node));
            node.Serve(KitchenMessage.Kind, _ => new Kitchen(Cooking));
            await node.StartAsync(Cancellation);
        }

        return _nodes[^1];
    }

    private void Cooking(CommandId? command)
    {
        if (_isBurning)
        {
            throw new InvalidOperationException("The kitchen is on fire.");
        }
    }

    private static async Task UntilAsync(Func<bool> isDone)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), "It never came.");
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }
}
