using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

public sealed class HeldEventTests : IAsyncDisposable
{
    private const string Position = "/=readers/weights";
    private const int MostHeld = 100;

    // Static: a projection is made from its key alone, and these tests run one after another.
    private static volatile Func<Packed, bool> _isBad = _ => false;

    private readonly FakeTimeProvider _time = new(DateTimeOffset.UnixEpoch.AddYears(60));
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly InMemoryEventLog _log = new();
    private readonly ConcurrentQueue<(ActorPath Actor, Exception Error)> _failed = new();
    private readonly List<ActorNode> _nodes = [];

    private int _lastCount;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>Throws for what the test says cannot be handled now.</summary>
    internal static void Check(Packed packed)
    {
        if (_isBad(packed))
        {
            throw new InvalidOperationException($"{packed.Count} is bad.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Fact]
    public async Task OnlyTheKeyThatFailsWaitsAndGoesOnInOrderOnceItCan()
    {
        _isBad = packed => packed is { Label: "tea", Count: 2 };
        var node = await StartAsync("a");
        Pack("tea", 1, 2, 3);
        Pack("salt", 1, 2);
        await UntilAsync(async () => await WeightsAsync(node, "salt") == "1 2 ");
        await UntilAsync(() => IsAsync(_store[Position]!.Contains("held", StringComparison.Ordinal)));

        // Those that come later are given too, which was not so while the whole kind waited.
        Pack("salt", 3);
        Pack("tea", 4);
        await UntilAsync(async () => await WeightsAsync(node, "salt") == "1 2 3 ");
        Assert.Equal("1 ", await WeightsAsync(node, "tea"));
        await UntilAsync(() => IsAsync(_store[Position] == """{"stream":"box-events","log":"1","last":1,"read":7,"held":{"tea":2}}"""));
        Assert.Equal(6UL, await node.CountUnreadAsync(WeightMessage.Kind, Cancellation));

        _isBad = _ => false;

        await UntilAsync(async () => await WeightsAsync(node, "tea") == "1 2 3 4 ");
        await UntilAsync(() => IsAsync(_store[Position] == """{"stream":"box-events","log":"1","last":7}"""));
        Pack("tea", 5);
        await UntilAsync(async () => await WeightsAsync(node, "tea") == "1 2 3 4 5 ");
    }

    [Fact]
    public async Task AnEventThatFailsIsReportedAtOnceWithWhatWentWrong()
    {
        _isBad = packed => packed.Count == 2;
        await StartAsync("a");
        Pack("tea", 1, 2);

        // The clock stands still, so it was tried once.
        await WaitAsync(() => IsAsync(!_failed.IsEmpty));

        var (actor, error) = Assert.Single(_failed);
        Assert.Equal("/weights/tea", actor.ToString());
        Assert.IsType<EventFailedException>(error);
        Assert.StartsWith("'/weights/tea' failed to handle event 2 of 'box-events', about 'box'", error.Message, StringComparison.Ordinal);
        Assert.Equal("2 is bad.", error.InnerException?.Message);

        await UntilAsync(() => IsAsync(_failed.Any(each => each.Error is MessageStuckException && each.Error.Message.StartsWith("Event 2 of 'box-events' was given 3 times", StringComparison.Ordinal))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AKeyIsStillHeldAfterANodeStopsAndGoesOnFromWhereItWas(bool isMended)
    {
        _isBad = packed => packed is { Label: "tea", Count: 2 };
        var first = await StartAsync("a");
        Pack("tea", 1, 2, 3);
        Pack("salt", 1);
        await HeldAsync("\"tea\":2");
        await first.DisposeAsync();
        Pack("tea", 4);
        Pack("salt", 2);

        _isBad = isMended ? _ => false : _isBad;
        var second = await StartAsync("b");

        await UntilAsync(async () => await WeightsAsync(second, "salt") == "1 2 ");
        if (isMended)
        {
            await UntilAsync(async () => await WeightsAsync(second, "tea") == "1 2 3 4 ");
        }
        else
        {
            await UntilAsync(() => IsAsync(_store[Position] == """{"stream":"box-events","log":"1","last":1,"read":6,"held":{"tea":2}}"""));
            Assert.Equal("1 ", await WeightsAsync(second, "tea"));
        }
    }

    [Fact]
    public async Task AKeyThatIsMendedAndFailsAtALaterEventIsHeldThere()
    {
        _isBad = packed => packed is { Label: "tea", Count: 2 or 4 };
        var node = await StartAsync("a");
        Pack("tea", 1, 2, 3, 4, 5);
        await HeldAsync("\"tea\":2");

        _isBad = packed => packed is { Label: "tea", Count: 4 };

        await HeldAsync("\"tea\":4");
        Assert.Equal("1 2 3 ", await WeightsAsync(node, "tea"));
        _isBad = _ => false;
        await UntilAsync(async () => await WeightsAsync(node, "tea") == "1 2 3 4 5 ");
    }

    [Fact]
    public async Task AQuestionAfterAnActorOfAKeyThatIsHeldFailsAtOnceAndOfAnotherIsAnswered()
    {
        _isBad = packed => packed is { Label: "tea", Count: 2 };
        var node = await StartAsync("a");
        Pack("tea", 2);
        Pack("salt", 1);
        await HeldAsync("\"tea\":1");
        var box = node.Get(BoxMessage.Kind, "box");

        // The clock stands still, so neither waits for its timeout.
        Assert.IsType<AskOutcome<string>.Failed>(await node.Get(WeightMessage.Kind, "tea").GetWeightsAsync(Cancellation, after: box).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
        Assert.Equal("1 ", (await node.Get(WeightMessage.Kind, "salt").GetWeightsAsync(Cancellation, after: box).AsTask().WaitAsync(TimeSpan.FromSeconds(10), Cancellation)).Require());
        Assert.Equal(string.Empty, await WeightsAsync(node, "tea"));

        var all = Assert.IsType<CatchUpOutcome.Held>(await node.CatchUpAsync(WeightMessage.Kind, Cancellation).WaitAsync(TimeSpan.FromSeconds(10), Cancellation));
        Assert.Contains("it fails to handle one", Assert.Throws<InvalidOperationException>(all.Require).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenTooManyKeysFailTheWholeKindWaitsAndThenMissesNothing()
    {
        _isBad = packed => packed.Label != "salt";
        for (var each = 0; each <= MostHeld; each++)
        {
            Pack($"k{each}", 1, 2);
        }

        var node = await StartAsync("a");

        await UntilAsync(() => IsAsync(_failed.Any(each => each.Error.Message.StartsWith("More than 100 keys of 'weights' fail", StringComparison.Ordinal))));
        Assert.Equal("""{"stream":"box-events","log":"1","last":0}""", _store[Position]);
        Assert.Equal(1, _failed.Count(each => each.Error.Message.StartsWith("More than 100", StringComparison.Ordinal)));

        _isBad = _ => false;

        await UntilAsync(() => IsAsync(_store[Position] == $$"""{"stream":"box-events","log":"1","last":{{_log.Events.Count}}}"""));
        for (var each = 0; each <= MostHeld; each++)
        {
            Assert.Equal("1 2 ", await WeightsAsync(node, $"k{each}"));
        }
    }

    [Fact]
    public async Task AHeldKeyCatchesUpWhileOthersGoOnBeingGivenEvents()
    {
        _isBad = packed => packed is { Label: "tea", Count: 1 };
        var node = await StartAsync("a");
        Pack("tea", 1);
        await HeldAsync("\"tea\":1");
        for (var each = 2; each <= 1000; each++)
        {
            Pack(each % 2 == 0 ? "tea" : "salt", each);
        }

        _isBad = _ => false;
        while (await WeightsAsync(node, "tea") is var weights && !weights.EndsWith($" {_lastCount} ", StringComparison.Ordinal))
        {
            Pack("salt", 0);
            Pack("tea", _log.Events.Count < 3000 ? _log.Events.Count : _lastCount + 1);
            _time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(TimeSpan.FromMilliseconds(3), TimeProvider.System, Cancellation);
        }

        await UntilAsync(async () => await node.CountUnreadAsync(WeightMessage.Kind, Cancellation) == 0);
        Assert.Equal(Given("tea"), await WeightsAsync(node, "tea"));
        Assert.Equal(Given("salt"), await WeightsAsync(node, "salt"));
    }

    [Fact]
    public async Task ABuildThatKnowsOfNoneThatAreHeldReadsAgainFromTheFirstOfThem()
    {
        _isBad = packed => packed is { Label: "tea", Count: 2 };
        var first = await StartAsync("a");
        Pack("tea", 1, 2);
        Pack("salt", 1, 2);
        await HeldAsync("\"tea\":2");
        await first.DisposeAsync();

        // As it would save the position.
        _store[Position] = """{"stream":"box-events","log":"1","last":1}""";
        _isBad = _ => false;
        var second = await StartAsync("b");

        await UntilAsync(async () => await second.CountUnreadAsync(WeightMessage.Kind, Cancellation) == 0);
        Assert.Equal("1 2 ", await WeightsAsync(second, "tea"));
        Assert.Equal("1 2 ", await WeightsAsync(second, "salt"));
    }

    [Fact]
    public async Task AKeyThatIsHeldGoesOnThoughASaveOfTheReaderFails()
    {
        _isBad = packed => packed is { Label: "tea", Count: 2 };
        var node = await StartAsync("a");
        Pack("tea", 1, 2, 3);
        await HeldAsync("\"tea\":2");

        // As if another reader had saved it since.
        _store[Position] = _store[Position];
        _isBad = _ => false;

        await UntilAsync(async () => await WeightsAsync(node, "tea") == "1 2 3 " && await node.CountUnreadAsync(WeightMessage.Kind, Cancellation) == 0);
    }

    private static Task<bool> IsAsync(bool value) => Task.FromResult(value);

    private static async Task<string> WeightsAsync(ActorNode node, string label) => (await node.Get(WeightMessage.Kind, label).GetWeightsAsync(Cancellation)).Require();

    private string Given(string label) => string.Concat(_log.Events
        .Select(each => BoxEvent.Stream.Decode(each.Json) is DecodeOutcome<BoxEvent>.Decoded { Message: Packed packed } && packed.Label == label ? $"{packed.Count} " : string.Empty));

    private void Pack(string label, params ReadOnlySpan<int> counts)
    {
        foreach (var count in counts)
        {
            _log.Add("box", BoxEvent.Stream.Encode(new Packed(count, label)));
            _lastCount = label == "tea" ? count : _lastCount;
        }
    }

    private Task HeldAsync(string held) => UntilAsync(() => IsAsync(_store[Position]!.Contains(held, StringComparison.Ordinal)));

    private async Task<ActorNode> StartAsync(string name)
    {
        var options = new ActorNodeOptions { Name = name, ActorFailed = (actor, error) => _failed.Enqueue((actor, error)) };
        var node = new ActorNode(options, new ActorBackend(_network, _store, _log), _time);
        _nodes.Add(node);
        node.Serve(BoxMessage.Kind, _ => new Box());
        node.Serve(WeightMessage.Kind, _ => new Weight());
        await node.StartAsync(Cancellation);
        return node;
    }

    private Task UntilAsync(Func<Task<bool>> isDone) => WaitAsync(isDone, TimeSpan.FromMilliseconds(100));

    private async Task WaitAsync(Func<Task<bool>> isDone, TimeSpan step = default)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await isDone())
        {
            Assert.True(
                TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10),
                $"read: {_store[Position]}, events: {_log.Events.Count}, failed: {string.Join(", ", _failed.Select(each => each.Error.Message).Distinct())}");
            _time.Advance(step);
            await Task.Delay(TimeSpan.FromMilliseconds(3), TimeProvider.System, Cancellation);
        }
    }
}
