namespace Meadowlark.Foundation.Actors.Tests;

public sealed class SendTests : IAsyncDisposable
{
    private const string First = "bank-1";
    private const string Second = "bank-2";

    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["vaults"] = [First, Second] });
    private static readonly string From = KeyOn(First, 0);
    private static readonly string Near = KeyOn(First, 1);
    private static readonly string Far = KeyOn(Second, 0);

    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly List<ActorNode> _nodes = [];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AMessageSentArrivesInOrderAndIsThenForgotten(bool far)
    {
        var first = await StartAsync(First);
        await StartAsync(Second);
        var to = far ? Far : Near;

        for (var coins = 1; coins <= 20; coins++)
        {
            first.Get(VaultMessage.Kind, From).Move(to, coins, false);
        }

        await ReceivedAsync(first, to, Enumerable.Range(1, 20));
        await ForgottenAsync();
    }

    [Fact]
    public async Task AHandlerThatFailsSendsNothing()
    {
        var first = await StartAsync(First);
        var from = first.Get(VaultMessage.Kind, From);

        Assert.IsType<DeliveryOutcome.Failed>(await from.DeliverAsync(new Move(Near, 1, true), null, null, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await from.DeliverAsync(new Move(Near, 2, false), null, null, Cancellation));

        await ReceivedAsync(first, Near, [2]);
        await ReceivedAsync(first, From, [-2]);
    }

    [Fact]
    public async Task AMessageWhoseAnswerIsLostIsHandledOnce()
    {
        var first = await StartAsync(First);
        await StartAsync(Second);
        _network.LoseAnswers(2);

        first.Get(VaultMessage.Kind, From).Move(Far, 1, false);
        first.Get(VaultMessage.Kind, From).Move(Far, 2, false);

        await ForgottenAsync();
        await ReceivedAsync(first, Far, [1, 2]);
    }

    [Fact]
    public async Task AMessageToANodeThatIsDownArrivesOnceItStarts()
    {
        var first = await StartAsync(First);
        Assert.IsType<DeliveryOutcome.Handled>(
            await first.Get(VaultMessage.Kind, From).DeliverAsync(new Move(Far, 1, false), null, null, Cancellation));
        Assert.Contains("\"unsent\":[{", _store[$"/vaults/{From}"], StringComparison.Ordinal);

        await StartAsync(Second);

        await ReceivedAsync(first, Far, [1]);
        await ForgottenAsync();
    }

    [Theory]
    [InlineData("""{"state":{"received":[]},"commands":{}}""")]
    [InlineData("""{"state":{"received":[5]},"commands":{"before":1}}""")]
    public async Task AMessageLeftByACrashIsSentWhenTheNodeStartsAndHandledOnce(string receiver)
    {
        // As a crash leaves them: the sender saved, and the receiver either not reached yet, or done but not yet known to be.
        _store[$"/vaults/{From}"] = $$$"""
            {"state":{"received":[-5]},"commands":{},"sends":{"source":"before","last":1,
            "unsent":[{"number":1,"kind":"vaults","key":"{{{Near}}}","message":{"Fill":{"coins":5} } } ] } }
            """;
        _store[$"/vaults/{Near}"] = receiver;

        var first = await StartAsync(First);

        await ForgottenAsync();
        await ReceivedAsync(first, Near, [5]);
    }

    [Fact]
    public async Task AStateSavedUnderAnUnreadableKeyIsReportedAndDoesNotHoldUpOthers()
    {
        var failed = new List<string>();
        var options = new ActorNodeOptions { Name = "bank", ActorFailed = (actor, _) => failed.Add(actor.ToString()) };
        var placement = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["accounts"] = ["bank"], ["vaults"] = ["bank"] });
        var node = new ActorNode(options, placement, _network, TimeProvider.System, _store);
        _nodes.Add(node);
        const string Unsent = """
            {"state":{"received":[-5]},"commands":{},"sends":{"source":"before","last":1,
            "unsent":[{"number":1,"kind":"vaults","key":"to","message":{"Fill":{"coins":5} } } ] } }
            """;
        _store["/accounts/ann"] = Unsent;
        _store[$"/vaults/{From}"] = Unsent;
        node.Serve(AccountMessage.Kind, _ => new Account(node));
        node.Serve(VaultMessage.Kind, _ => new Vault(node));

        await node.StartAsync(Cancellation);

        await ForgottenAsync();
        await ReceivedAsync(node, "to", [5]);
        Assert.Equal(["/accounts/ann"], failed);
    }

    [Fact]
    public async Task ASendWhoseSaveWasDoneButNotAnsweredArrivesOnce()
    {
        var first = await StartAsync(First);
        var from = first.Get(VaultMessage.Kind, From);
        var command = new CommandId("bank", 1);
        _store.LoseNextAnswer = true;

        Assert.IsType<DeliveryOutcome.Failed>(await from.DeliverAsync(new Move(Near, 1, false), null, command, Cancellation));
        Assert.IsType<DeliveryOutcome.Handled>(await from.DeliverAsync(new Move(Near, 1, false), null, command, Cancellation));

        await ForgottenAsync();
        await ReceivedAsync(first, Near, [1]);
    }

    [Fact]
    public async Task AnActorThatIsNotServedByANodeCannotSend()
    {
        var first = await StartAsync(First);
        await using var system = new ChannelActorSystem(TimeProvider.System, Ignored.Failure, _store);
        var failure = new TaskCompletionSource<Exception>();
        var options = new SpawnOptions
        {
            Supervision = (_, error) =>
            {
                failure.TrySetResult(error);
                return new SupervisorDirective.Stop();
            },
        };

        system.Spawn("loose", () => new Vault(first), options).Move(Near, 1, false);

        Assert.Contains("only an IStateful actor served by a node", (await failure.Task.WaitAsync(Cancellation)).Message, StringComparison.Ordinal);
    }

    private static string KeyOn(string node, int skip) =>
        Enumerable.Range(0, 100).Select(each => $"{each}").Where(key => Placement.OwnerOf("vaults", key) == node).Skip(skip).First();

    private static async Task ReceivedAsync(ActorNode node, string key, IEnumerable<int> expected)
    {
        IReadOnlyList<int> received = [];
        var deadline = TimeProvider.System.GetTimestamp();
        while (TimeProvider.System.GetElapsedTime(deadline) < TimeSpan.FromSeconds(10))
        {
            received = (await node.Get(VaultMessage.Kind, key).GetReceivedAsync(Cancellation)).Require();
            if (received.SequenceEqual(expected))
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System, Cancellation);
        }

        Assert.Equal(expected, received);
    }

    private async Task ForgottenAsync()
    {
        while (_store[$"/vaults/{From}"]?.Contains("\"unsent\":[]", StringComparison.Ordinal) is not true)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System, Cancellation);
        }
    }

    private async Task<ActorNode> StartAsync(string name)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, Placement, _network, TimeProvider.System, _store);
        _nodes.Add(node);
        node.Serve(VaultMessage.Kind, _ => new Vault(node));
        await node.StartAsync(Cancellation);
        return node;
    }
}
