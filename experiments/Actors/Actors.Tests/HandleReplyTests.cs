using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Replies to requests sent with <c>Send</c>, which come to the sender's <c>HandleReply</c>.</summary>
public sealed class HandleReplyTests : IAsyncDisposable
{
    private const string Here = "here";
    private const string There = "there";
    private const string BuyerPath = "/buyers/ann";
    private const string SellerPath = "/sellers/bob";

    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly List<ActorNode> _nodes = [];
    private readonly ConcurrentQueue<Exception> _supervised = new();
    private int _handled;
    private int _failuresLeft;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(Here)]
    [InlineData(There)]
    public async Task EachReplyComesOnceInOrderWithItsRequestAndWhoGaveIt(string sellers)
    {
        var node = await StartBothAsync(sellers);

        for (var each = 1; each <= 10; each++)
        {
            Buy(node, "bob", $"i{each}");
        }

        await ReceiptsAsync(node, [.. Enumerable.Range(1, 10).Select(each => $"i{each} from bob: i{each} #{each}")]);
        Assert.Equal(10, _handled);
    }

    [Fact]
    public async Task AReplyThatIsLostIsGivenAgainWithoutDoingItAgain()
    {
        var node = await StartBothAsync(There);
        _network.LoseAnswers(2);

        Buy(node, "bob", "tea");
        Buy(node, "bob", "jam");

        await ReceiptsAsync(node, ["tea from bob: tea #1", "jam from bob: jam #2"]);
    }

    [Fact]
    public async Task AnActorThatKeepsNoStateRepliesTooAndIsAskedAgain()
    {
        var node = await StartBothAsync(There);
        _network.LoseAnswers(1);

        Buy(node, "loose", "tea");

        await ReceiptsAsync(node, ["tea from loose: tea loose"]);
    }

    [Fact]
    public async Task AReplyWhoseHandlerFailsComesAgainAndWhatThatSentDoesNotGo()
    {
        var node = await StartBothAsync(Here);
        _failuresLeft = 2;

        Buy(node, "bob", "pair");

        await ReceiptsAsync(node, ["pair from bob: pair #1", "second from bob: second #2"]);
        Assert.Equal(4, _handled);
        Assert.Equal(2, _supervised.Count);
    }

    [Fact]
    public async Task AReplyWhoseSaveWasDoneButNotAnsweredIsHandledOnce()
    {
        var node = await StartBothAsync(Here);
        Buy(node, "bob", "tea");
        await ReceiptsAsync(node, ["tea from bob: tea #1"]);
        _failuresLeft = -1;

        Buy(node, "bob", "jam");

        await ReceiptsAsync(node, ["tea from bob: tea #1", "jam from bob: jam #2"]);
        Assert.Contains(_supervised, error => error is TimeoutException);
        Assert.Equal(2, _handled);
    }

    [Fact]
    public async Task AReplyACrashLeftIsGivenOnceTheSenderStarts()
    {
        _store[BuyerPath] = """
            {"state":{"receipts":[]},"commands":{},"sends":{"source":"before","last":1,"unsent":[
            {"number":1,"kind":"sellers","key":"bob","message":{"Sell":{"item":"tea","way":"Return"} },"wantsReply":true} ] } }
            """;
        _store[SellerPath] = """{"state":{"sold":7},"commands":{"before":1},"replies":{"before":"tea #7"} }""";

        var node = await StartBothAsync(Here);

        await ReceiptsAsync(node, ["tea from bob: tea #7"]);
    }

    [Fact]
    public async Task AReplyIsNotKeptOnceItsSenderHasIt()
    {
        var node = await StartBothAsync(Here);
        Buy(node, "bob", "tea");
        await UntilSavedAsync(SellerPath, "\"replies\":{");
        await ReceiptsAsync(node, ["tea from bob: tea #1"]);

        // Its sender says so soon after, which is saved with the next command.
        var started = TimeProvider.System.GetTimestamp();
        for (var number = 1ul; _store[SellerPath]?.Contains("tea #1", StringComparison.Ordinal) is true; number++)
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10), _store[SellerPath]);
            _ = await node.Get(SellerMessage.Kind, "bob").DeliverAsync(new Sell("jam", SellerWay.Return), null, new CommandId("shelf", number), Cancellation);
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }

    [Fact]
    public async Task AMessageSentBeforeItsReplyWasHandledIsForgottenWithoutOne()
    {
        _store[BuyerPath] = """
            {"state":{"receipts":[]},"commands":{},"sends":{"source":"before","last":1,"unsent":[
            {"number":1,"kind":"sellers","key":"bob","message":{"Sell":{"item":"tea","way":"Return"} } } ] } }
            """;

        var node = await StartBothAsync(Here);

        await UntilSavedAsync(BuyerPath, "\"unsent\":[]");
        await ReceiptsAsync(node, []);
        Assert.Contains("\"sold\":1", _store[SellerPath], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(SellerWay.Keep, "its handler returned without replying")]
    [InlineData(SellerWay.Run, "cannot be replied to by work beside the actor")]
    [InlineData(SellerWay.Forward, "cannot be passed on")]
    public async Task AReplyThatACrashCouldLoseIsRefused(SellerWay way, string problem)
    {
        var node = await StartBothAsync(Here);

        node.Get(BuyerMessage.Kind, "ann").Tell(new Buy("bob", "tea", way));

        while (_supervised.IsEmpty)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }

        Assert.Contains(problem, _supervised.First().Message, StringComparison.Ordinal);
        Assert.Null(_store[SellerPath]);
        await ReceiptsAsync(node, []);
    }

    [Fact]
    public async Task ARequestWhoseReplyIsHandledIsNeverSetAside()
    {
        var node = await StartBothAsync(Here, setAsideAfter: 1);

        node.Get(BuyerMessage.Kind, "ann").Tell(new Buy("bob", "tea", SellerWay.Keep));

        while (_supervised.Count < 3)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }

        Assert.Null(_store[SellerPath]);
    }

    private static void Buy(ActorNode node, string from, string item) => node.Get(BuyerMessage.Kind, "ann").Tell(new Buy(from, item, SellerWay.Return));

    private static async Task ReceiptsAsync(ActorNode node, IReadOnlyList<string> expected)
    {
        IReadOnlyList<string> receipts = [];
        var started = TimeProvider.System.GetTimestamp();
        while (TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(10))
        {
            // A question fails with a save it was joined to.
            receipts = await node.Get(BuyerMessage.Kind, "ann").GetReceiptsAsync(Cancellation) is AskOutcome<IReadOnlyList<string>>.Replied { Value: var known } ? known : receipts;
            if (receipts.Count >= expected.Count)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }

        Assert.Equal(expected, receipts);
    }

    private async Task UntilSavedAsync(string path, string expected)
    {
        while (_store[path]?.Contains(expected, StringComparison.Ordinal) is not true)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
    }

    private async Task<ActorNode> StartBothAsync(string sellers, int? setAsideAfter = null)
    {
        var placement = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["buyers"] = [Here], ["sellers"] = [sellers] });
        var options = new SpawnOptions { SetAsideAfter = setAsideAfter, Supervision = Resume };
        foreach (var name in new[] { There, Here })
        {
            var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, placement, _network, TimeProvider.System, _store);
            _nodes.Add(node);
            node.Serve(SellerMessage.Kind, key => key == "loose" ? (IActorRole<SellerMessage>)new LooseSeller() : new Seller(node), options);
            node.Serve(BuyerMessage.Kind, _ => new Buyer(Receiving), options);
            await node.StartAsync(Cancellation);
        }

        return _nodes[^1];
    }

    // Fails as often as it is told to, or once has the save that follows be done but not answered.
    private void Receiving()
    {
        _handled++;
        if (_failuresLeft > 0)
        {
            _failuresLeft--;
            throw new InvalidOperationException("The receipt could not be read.");
        }

        _store.LoseNextAnswer = _failuresLeft < 0;
        _failuresLeft = 0;
    }

    private SupervisorDirective.Resume Resume(ActorPath actor, Exception error)
    {
        _supervised.Enqueue(error);
        return new SupervisorDirective.Resume();
    }
}
