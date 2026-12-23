using System.Text;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

public sealed class NodeTests : IAsyncDisposable
{
    private const string First = "bank-1";
    private const string Second = "bank-2";
    private const string Client = "client";

    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["accounts"] = [First, Second] });

    // One key per owner, so a test says where its actor lives by the key it uses.
    private static readonly AccountId OnFirst = KeyOn(First);
    private static readonly AccountId OnSecond = KeyOn(Second);

    private readonly InMemoryNetwork _network = new();
    private readonly FakeTimeProvider _time = new();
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
    public async Task AnActorIsUsedAlikeFromItsOwnNodeAndFromOthers()
    {
        var first = await StartBankAsync(First);
        var second = await StartBankAsync(Second);
        var client = await StartAsync(Node(Client));

        foreach (var node in new[] { first, second, client })
        {
            node.Get(AccountMessage.Kind, OnFirst).Tell(new Deposit(10.5m));
        }

        foreach (var node in new[] { first, second, client })
        {
            Assert.Equal([10.5m, 10.5m, 10.5m], (await node.Get(AccountMessage.Kind, OnFirst).GetHistoryAsync(Cancellation)).Require());
        }
    }

    [Fact]
    public async Task AUnionReplyCrossesNodes()
    {
        await StartBankAsync(First);
        var account = (await StartAsync(Node(Client))).Get(AccountMessage.Kind, OnFirst);
        account.Tell(new Deposit(5m));

        Withdrawal refused = (await account.WithdrawAsync(8m, Cancellation)).Require();
        Withdrawal taken = (await account.WithdrawAsync(4m, Cancellation)).Require();

        Assert.Equal(new InsufficientFunds(3m, null), refused.Value);
        Assert.Equal(new Withdrawn(1m), taken.Value);
    }

    [Fact]
    public async Task ARequestPassedToAThirdNodeIsAnsweredToTheFirstAsker()
    {
        await StartBankAsync(First);
        await StartBankAsync(Second);
        var client = await StartAsync(Node(Client));
        client.Get(AccountMessage.Kind, OnSecond).Tell(new Deposit(7m));

        var reply = await client.Get(AccountMessage.Kind, OnFirst).WithdrawFromAsync(OnSecond, 2m, Cancellation);

        Assert.Equal(new Withdrawn(5m), reply.Require().Value);
    }

    [Fact]
    public async Task ARemoteDeliverySaysWhetherTheActorHandledIt()
    {
        await StartBankAsync(First);
        var account = (await StartAsync(Node(Client))).Get(AccountMessage.Kind, OnFirst);

        Assert.IsType<DeliveryOutcome.Handled>(await account.DeliverAsync(new Deposit(1m), null, null, Cancellation));
        Assert.IsType<DeliveryOutcome.Failed>(await account.DeliverAsync(new Break("boom"), null, null, Cancellation));
    }

    [Fact]
    public async Task AnActorOnANodeThatIsNotRunningIsUnreachable()
    {
        var account = (await StartAsync(Node(Client))).Get(AccountMessage.Kind, OnFirst);

        var asked = await account.GetHistoryAsync(Cancellation);

        Assert.Equal(new TellOutcome.Unreachable(First), Assert.IsType<AskOutcome<IReadOnlyList<decimal>>.NotAccepted>(asked).Reason);
    }

    [Fact]
    public async Task ARemoteAskWithNoReplyTimesOut()
    {
        await StartBankAsync(First);
        var account = (await StartAsync(Node(Client))).Get(AccountMessage.Kind, OnFirst);
        var limit = TimeSpan.FromSeconds(1);

        var asked = account.IgnoreAsync(Cancellation, limit);
        _time.Advance(limit);

        Assert.IsType<AskOutcome<int>.TimedOut>(await asked);
    }

    [Fact]
    public async Task ANodeWithAnotherPlacementIsRefusedRatherThanGivenASecondCopy()
    {
        await StartBankAsync(First);
        var astray = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["accounts"] = [First] });
        var client = await StartAsync(Node(Client, astray));

        var told = await client.Get(AccountMessage.Kind, OnSecond).TellAsync(new Deposit(1m), Cancellation);

        Assert.Contains($"which its placement puts on '{Second}'", Assert.IsType<TellOutcome.Refused>(told).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondNodeOfOneNameDoesNotStart()
    {
        await StartBankAsync(First);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartBankAsync(First));

        Assert.Contains("'bank-1' is already running", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MessagesFromOneSenderArriveInOrder()
    {
        await StartBankAsync(First);
        var account = (await StartAsync(Node(Client))).Get(AccountMessage.Kind, OnFirst);
        var amounts = Enumerable.Range(1, 200).Select(each => (decimal)each).ToList();

        foreach (var amount in amounts)
        {
            account.Tell(new Deposit(amount));
        }

        Assert.Equal(amounts, (await account.GetHistoryAsync(Cancellation)).Require());
    }

    [Theory]
    [InlineData("""{"Deposit":{"amount":"ten"}}""", "Number")]
    [InlineData("""{"Deposit":{}}""", "'amount'")]
    [InlineData("""{"Deposit":{"amount":1,"extra":2}}""", "'extra'")]
    [InlineData("""{"Deposit":{"amount":1,"amount":2}}""", "amount")]
    [InlineData("""{"Donate":{"amount":1}}""", "'Donate'")]
    [InlineData("""{"Ignore":{"replyTo":"x/1"}}""", "but found 'replyTo'")]
    [InlineData("nonsense", "invalid")]
    public void AMalformedMessageIsRefusedWithWhatIsWrong(string json, string expected)
    {
        var outcome = AccountMessage.Kind.Decode(Encoding.UTF8.GetBytes(json));

        Assert.Contains(expected, Assert.IsType<DecodeOutcome<AccountMessage>.Malformed>(outcome).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AMessageForABrokerReadsBackAsItWasWritten()
    {
        var json = AccountMessage.Kind.Encode(new Deposit(10.50m));

        Assert.Equal("""{"Deposit":{"amount":10.50}}""", Encoding.UTF8.GetString(json));
        Assert.Equal(new Deposit(10.50m), Assert.IsType<DecodeOutcome<AccountMessage>.Decoded>(AccountMessage.Kind.Decode(json)).Message.Value);
    }

    [Fact]
    public void AddingANodeMovesActorsOnlyToIt()
    {
        var wider = new RendezvousPlacement(new Dictionary<string, IReadOnlyList<string>> { ["accounts"] = [Second, "bank-3", First] });

        var moved = Enumerable.Range(0, 300)
            .Select(each => $"{each}")
            .Where(key => wider.OwnerOf("accounts", key) != Placement.OwnerOf("accounts", key))
            .ToList();

        Assert.InRange(moved.Count, 50, 150);
        Assert.All(moved, key => Assert.Equal("bank-3", wider.OwnerOf("accounts", key)));
    }

    private static AccountId KeyOn(string node) => Enumerable.Range(0, 100).Select(each => new AccountId(each))
        .First(key => Placement.OwnerOf("accounts", AccountMessage.Kind.EncodeKey(key)) == node);

    private ActorNode Node(string name, IActorPlacement? placement = null)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, placement ?? Placement, _network, _time);
        _nodes.Add(node);
        return node;
    }

    private Task<ActorNode> StartBankAsync(string name)
    {
        var node = Node(name);
        node.Serve(AccountMessage.Kind, _ => new Account(node));
        return StartAsync(node);
    }

    private static async Task<ActorNode> StartAsync(ActorNode node)
    {
        await node.StartAsync(Cancellation);
        return node;
    }
}
