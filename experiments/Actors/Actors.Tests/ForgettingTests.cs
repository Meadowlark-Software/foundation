using System.Text;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>What a receiver remembers of those that sent to it, and for how long.</summary>
public sealed class ForgettingTests : IAsyncDisposable
{
    private const string Near = "bank-1";
    private const string Far = "bank-2";
    private const string To = "to";

    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    private readonly FakeTimeProvider _time = new();
    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly List<ActorNode> _nodes = [];
    private ulong _deliveries;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private string Saved => _store[$"/vaults/{To}"] ?? string.Empty;

    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes)
        {
            await node.DisposeAsync();
        }
    }

    [Theory]
    [InlineData(Near)]
    [InlineData(Far)]
    public async Task SendersThatAreDoneAreForgottenAfterAMinute(string receiver)
    {
        var node = await StartAsync(receiver);
        for (var sender = 0; sender < 20; sender++)
        {
            await SendAsync(node, $"from-{sender}");
        }

        // Each is named twice once its notice is saved.
        await SavesAsync(node, "/vaults/from-", 40);
        _time.Advance(Minute);
        await SavesAsync(node, "/vaults/from-", 0);

        Assert.DoesNotContain("finished", Saved, StringComparison.Ordinal);
        Assert.Equal(20, (await ReceivedAsync(node)).Count(coins => coins == 1));
    }

    [Fact]
    public async Task ARepeatThatComesLateIsStillKnown()
    {
        var node = await StartAsync(Near);
        await SendAsync(node, "from");
        await SavesAsync(node, "/vaults/from@", 2);
        var source = Saved.Split('"').First(part => part.StartsWith("/vaults/from@", StringComparison.Ordinal));
        _time.Advance(Minute - TimeSpan.FromSeconds(1));

        await DeliverAsync(node, 1, new CommandId(source, 1));

        Assert.Single(await ReceivedAsync(node), coins => coins == 1);
    }

    [Fact]
    public async Task ANoticeOutlivesARestart()
    {
        var node = await StartAsync(Near);
        await SendAsync(node, "from");
        await SavesAsync(node, "/vaults/from@", 2);
        await node.DisposeAsync();
        _time.Advance(Minute);

        await SavesAsync(await StartAsync(Near), "/vaults/from@", 0);
    }

    [Fact]
    public async Task ANoticeOutlivesASaveThatFails()
    {
        var node = await StartAsync(Near);
        await DeliverAsync(node, 1, new CommandId("source", 1));
        await FinishAsync(1);
        _store.BeforeSave = Task.FromException(new TimeoutException("The store is down."));
        Assert.IsType<DeliveryOutcome.Failed>(
            await node.Get(VaultMessage.Kind, To).DeliverAsync(new Fill(2), null, new CommandId("other", 1), Cancellation));
        _store.BeforeSave = Task.CompletedTask;
        _time.Advance(Minute);

        await DeliverAsync(node, 2, new CommandId("other", 1));

        Assert.DoesNotContain("\"source\"", Saved, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANoticeOfAnEarlierMessageForgetsNothing()
    {
        var node = await StartAsync(Near);
        await DeliverAsync(node, 1, new CommandId("source", 1));
        await DeliverAsync(node, 2, new CommandId("source", 2));
        await FinishAsync(1);
        await DeliverAsync(node, 0, new CommandId("other", 1));
        _time.Advance(Minute);
        await DeliverAsync(node, 0, new CommandId("other", 2));

        await DeliverAsync(node, 2, new CommandId("source", 2));

        Assert.Equal([1, 2, 0, 0], await ReceivedAsync(node));
    }

    [Fact]
    public async Task AMessageAfterANoticeStartsAgain()
    {
        var node = await StartAsync(Near);
        await DeliverAsync(node, 1, new CommandId("source", 1));
        await FinishAsync(1);
        await DeliverAsync(node, 0, new CommandId("other", 1));
        await DeliverAsync(node, 2, new CommandId("source", 2));
        _time.Advance(Minute);
        await DeliverAsync(node, 0, new CommandId("other", 2));

        await DeliverAsync(node, 2, new CommandId("source", 2));

        Assert.Equal([1, 0, 2, 0], await ReceivedAsync(node));
    }

    [Fact]
    public async Task ANoticeAloneSavesNothing()
    {
        var node = await StartAsync(Near);
        await DeliverAsync(node, 1, new CommandId("source", 1));
        var saves = _store.Saves;

        await FinishAsync(1);
        _time.Advance(Minute);
        await ReceivedAsync(node);

        Assert.Equal(saves, _store.Saves);
    }

    [Fact]
    public async Task AnActorThatStopsForgetsThoseThatAreDone()
    {
        var node = await StartAsync(Near);
        await DeliverAsync(node, 1, new CommandId("source", 1));
        await FinishAsync(1);
        await ReceivedAsync(node);
        _time.Advance(Minute);

        await node.DisposeAsync();

        Assert.Equal("""{"state":{"received":[1]},"commands":{}}""", Saved);
    }

    private static async Task SendAsync(ActorNode node, string sender) => Assert.IsType<DeliveryOutcome.Handled>(
        await node.Get(VaultMessage.Kind, sender).DeliverAsync(new Move(To, 1, false), null, null, Cancellation));

    private static async Task DeliverAsync(ActorNode node, int coins, CommandId command) => Assert.IsType<DeliveryOutcome.Handled>(
        await node.Get(VaultMessage.Kind, To).DeliverAsync(new Fill(coins), null, command, Cancellation));

    private static async Task<IReadOnlyList<int>> ReceivedAsync(ActorNode node) =>
        (await node.Get(VaultMessage.Kind, To).GetReceivedAsync(Cancellation)).Require();

    private async Task FinishAsync(int number) => await _network.SendAsync(
        Near, Encoding.UTF8.GetBytes($$$"""{"kind":"vaults","key":"to","finished":{"source":"source","number":{{{number}}},"waitMs":5000}}"""));

    /// <summary>Has the receiver save until what it saved has some text so many times.</summary>
    private async Task SavesAsync(ActorNode node, string text, int times)
    {
        var started = TimeProvider.System.GetTimestamp();
        do
        {
            Assert.True(TimeProvider.System.GetElapsedTime(started) < TimeSpan.FromSeconds(5), $"Still saved: {Saved}");
            await DeliverAsync(node, 0, new CommandId("test", ++_deliveries));
            await Task.Delay(TimeSpan.FromMilliseconds(5), TimeProvider.System, Cancellation);
        }
        while (Saved.Split(text).Length - 1 != times);
    }

    /// <summary>Starts the node that sends, and the one that receives if that is another.</summary>
    private async Task<ActorNode> StartAsync(string receiver)
    {
        var placement = new Fixed(receiver);
        var started = _nodes.Count;
        foreach (var name in new[] { Near, receiver }.Distinct())
        {
            var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, placement, _network, _time, _store);
            _nodes.Add(node);
            node.Serve(VaultMessage.Kind, _ => new Vault(node));
            await node.StartAsync(Cancellation);
        }

        return _nodes[started];
    }

    private sealed class Fixed : IActorPlacement
    {
        private readonly string _receiver;

        public Fixed(string receiver)
        {
            _receiver = receiver;
        }

        public string OwnerOf(string kind, string key) => key == To ? _receiver : Near;
    }
}
