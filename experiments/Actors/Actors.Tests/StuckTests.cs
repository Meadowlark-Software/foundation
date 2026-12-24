using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What becomes of a message that was sent, but whose handler keeps failing.</summary>
public sealed class StuckTests : IAsyncDisposable
{
    private const string Bank = "bank";
    private const string To = "to";

    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["vaults"] = [Bank] });

    private readonly FakeTimeProvider _time = new();
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly ConcurrentQueue<(string Actor, Exception Error)> _reports = new();
    private readonly List<ActorNode> _nodes = [];
    private volatile bool _isBroken = true;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Fact]
    public async Task AMessageThatKeepsFailingIsReportedOnceAndThoseAfterItWait()
    {
        var node = await StartAsync(setAsideAfter: null);
        await SendAsync(node, Refusing.Bad);
        await SendAsync(node, 1);

        await UntilAsync(() => !_reports.IsEmpty);
        await AdvanceAsync(20);

        var (actor, error) = Assert.Single(_reports);
        Assert.Equal("/vaults/to", actor);
        Assert.StartsWith("Message 1 from '/vaults/from' was given 10 times without being handled, the last being Failed.", Assert.IsType<MessageStuckException>(error).Message, StringComparison.Ordinal);
        Assert.Empty(await ReceivedAsync(node));

        _isBroken = false;
        await UntilAsync(async () => (await ReceivedAsync(node)).SequenceEqual([Refusing.Bad, 1]));
    }

    [Fact]
    public async Task AMessageSetAsideLetsThoseAfterItPassAndIsHandledOnceItCanBe()
    {
        var node = await StartAsync(setAsideAfter: 3);
        await SendAsync(node, Refusing.Bad);
        await SendAsync(node, 1);

        await UntilAsync(async () => (await ReceivedAsync(node)).SequenceEqual([1]));
        var (_, error) = Assert.Single(_reports);
        Assert.Contains("failed 3 times to handle message 1 of", error.Message, StringComparison.Ordinal);
        Assert.IsType<InvalidOperationException>(error.InnerException);
        Assert.Contains("\"setAside\":[{", _store["/vaults/to"], StringComparison.Ordinal);

        // Still failing at the next start, and kept.
        await node.DisposeAsync();
        node = await StartAsync(setAsideAfter: 3);
        await UntilAsync(() => _reports.Count == 2);
        Assert.Contains("still fails", _reports.Last().Error.Message, StringComparison.Ordinal);

        // Nobody sends to it: the node starts it for what it set aside.
        await node.DisposeAsync();
        _isBroken = false;
        await StartAsync(setAsideAfter: 3);
        await UntilAsync(() => _store["/vaults/to"]?.Contains("setAside", StringComparison.Ordinal) is false);

        Assert.StartsWith($$"""{"state":{"received":[1,{{Refusing.Bad}}]}""", _store["/vaults/to"], StringComparison.Ordinal);
        Assert.Equal(2, _reports.Count);
    }

    [Fact]
    public async Task AMessageSetAsideWhoseSenderNeverLearnedOfItIsNotSetAsideAgain()
    {
        var node = await StartAsync(setAsideAfter: 1);
        _store.FailSavesOf = "/vaults/to";
        await SendAsync(node, Refusing.Bad);
        var unsent = _store["/vaults/from"];
        _store.FailSavesOf = null;
        await UntilAsync(() => _store["/vaults/from"]?.Contains("\"unsent\":[]", StringComparison.Ordinal) is true);

        // As if the node ended before the sender saved that.
        await node.DisposeAsync();
        _store["/vaults/from"] = unsent;
        await StartAsync(setAsideAfter: 1);
        await UntilAsync(() => _store["/vaults/from"]?.Contains("\"unsent\":[]", StringComparison.Ordinal) is true);

        Assert.Equal(2, _store["/vaults/to"]?.Split("\"Fill\"").Length);
    }

    [Fact]
    public async Task AMessageSetAsideIsReportedThoughTheAnswerToItsSaveIsLost()
    {
        var node = await StartAsync(setAsideAfter: 1);
        _store.FailSavesOf = "/vaults/to";
        await SendAsync(node, Refusing.Bad);
        await UntilAsync(() => !_reports.IsEmpty);
        await node.DisposeAsync();
        _reports.Clear();
        _store.FailSavesOf = null;

        await StartAsync(setAsideAfter: 1, loseNextAnswer: true);
        await UntilAsync(() => _store["/vaults/to"]?.Contains("\"setAside\":[{", StringComparison.Ordinal) is true);

        Assert.Contains(_reports, report => report.Error is MessageStuckException);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMessageSetAsideCanBeFoundTriedAgainAndDroppedFromAnyNode(bool isRetry)
    {
        var node = await StartAsync(setAsideAfter: 1);
        await SendAsync(node, Refusing.Bad);
        await UntilAsync(() => _store["/vaults/to"]?.Contains("\"setAside\":[{", StringComparison.Ordinal) is true);
        await using var office = new ActorNode(new ActorNodeOptions { Name = "office", ActorFailed = Ignored.Failure }, Placement, _network, _time, _store);
        await office.StartAsync(Cancellation);
        var queue = office.SetAside(VaultMessage.Kind);

        var found = Assert.Single(await queue.ListAsync(Cancellation).ToListAsync(Cancellation));
        Assert.Equal((To, 1ul), (found.Key, found.Command.Number));
        Assert.Equal(new Fill(Refusing.Bad), Assert.IsType<DecodeOutcome<VaultMessage>.Decoded>(found.Message).Message.Value);

        Assert.False(await queue.RetryAsync(found, Cancellation));
        Assert.Single(await queue.ListAsync(Cancellation).ToListAsync(Cancellation));

        _isBroken = false;
        Assert.True(await (isRetry ? queue.RetryAsync(found, Cancellation) : queue.DropAsync(found, Cancellation)));
        Assert.Empty(await queue.ListAsync(Cancellation).ToListAsync(Cancellation));
        Assert.Equal(isRetry ? [Refusing.Bad] : [], await ReceivedAsync(node));

        Assert.False(await queue.RetryAsync(found, Cancellation));
        Assert.False(await queue.DropAsync(found, Cancellation));
    }

    [Fact]
    public async Task AMessageThatCannotBeSetAsideComesAgain()
    {
        var node = await StartAsync(setAsideAfter: 1);
        _store.FailSavesOf = "/vaults/to";
        await SendAsync(node, Refusing.Bad);
        await AdvanceAsync(5);
        Assert.Null(_store["/vaults/to"]);

        _store.FailSavesOf = null;

        await UntilAsync(() => _store["/vaults/to"]?.Contains("\"setAside\":[{", StringComparison.Ordinal) is true);
    }

    [Fact]
    public async Task ANodeThatIsDownIsNotReported()
    {
        var elsewhere = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["vaults"] = ["other"] });
        var node = new ActorNode(
            new ActorNodeOptions { Name = Bank, ActorFailed = Report }, new Split(elsewhere, Placement), _network, _time, _store);
        _nodes.Add(node);
        node.Serve(VaultMessage.Kind, _ => new Vault());
        await node.StartAsync(Cancellation);

        await SendAsync(node, 1);
        // Ten tries take 111 seconds, and more than twice that is passed here.
        await AdvanceAsync(130);

        Assert.Empty(_reports);
    }

    private static async Task SendAsync(ActorNode node, int coins) => Assert.IsType<DeliveryOutcome.Handled>(
        await node.Get(VaultMessage.Kind, "from").DeliverAsync(new Move(To, coins, false), null, null, Cancellation));

    private static async Task<IReadOnlyList<int>> ReceivedAsync(ActorNode node) =>
        (await node.Get(VaultMessage.Kind, To).GetReceivedAsync(Cancellation)).Require();

    private Task UntilAsync(Func<bool> isDone) => UntilAsync(() => Task.FromResult(isDone()));

    /// <summary>Advances the time, in which messages are tried again, until something is so.</summary>
    private async Task UntilAsync(Func<Task<bool>> isDone)
    {
        var started = TimeProvider.System.GetTimestamp();
        while (!await isDone())
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), $"Still saved: {_store["/vaults/to"]}");
            await AdvanceAsync(1);
        }
    }

    private async Task AdvanceAsync(int tries)
    {
        for (var each = 0; each < tries; each++)
        {
            _time.Advance(TimeSpan.FromSeconds(2));
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }

    private async Task<ActorNode> StartAsync(int? setAsideAfter, bool loseNextAnswer = false)
    {
        _store.LoseNextAnswer = loseNextAnswer;

        // A busy computer may take long over one try, while the test advances the time. That is not to end the try.
        var options = new ActorNodeOptions { Name = Bank, ActorFailed = Report, ReplyTimeout = TimeSpan.FromDays(1) };
        var node = new ActorNode(options, Placement, _network, _time, _store);
        _nodes.Add(node);
        node.Serve(
            VaultMessage.Kind,
            _ => new Refusing(new Vault(), () => _isBroken),
            new SpawnOptions { SetAsideAfter = setAsideAfter, Supervision = (_, _) => new SupervisorDirective.Resume() });
        await node.StartAsync(Cancellation);
        return node;
    }

    // What the handler throws each time is told as well.
    private void Report(ActorPath actor, Exception error)
    {
        if (error is not InvalidOperationException)
        {
            _reports.Enqueue((actor.ToString(), error));
        }
    }

    /// <summary>A vault that cannot take one amount while it is broken.</summary>
    private sealed class Refusing : ISavedActor<VaultMessage, VaultState>
    {
        public const int Bad = 13;

        private readonly Vault _vault;
        private readonly Func<bool> _isBroken;

        public Refusing(Vault vault, Func<bool> isBroken)
        {
            _vault = vault;
            _isBroken = isBroken;
        }

        public VaultState State => _vault.State;

        public void WriteState(WireWriter writer) => ((IStateful)_vault).WriteState(writer);

        public void ReadState(WireReader reader) => ((IStateful)_vault).ReadState(reader);

        public ValueTask Receive(VaultMessage message, ISavedContext<VaultMessage> context) =>
            message is Fill { Coins: Bad } && _isBroken() ? throw new InvalidOperationException("The vault cannot take 13.") : _vault.Receive(message, context);
    }

    /// <summary>Puts the receiver on a node that is not running.</summary>
    private sealed class Split : IActorPlacement
    {
        private readonly IActorPlacement _receiver;
        private readonly IActorPlacement _others;

        public Split(IActorPlacement receiver, IActorPlacement others)
        {
            _receiver = receiver;
            _others = others;
        }

        public string OwnerOf(string kind, string key) => (key == To ? _receiver : _others).OwnerOf(kind, key);
    }
}
