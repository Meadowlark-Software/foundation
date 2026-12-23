namespace Meadowlark.Foundation.Actors.Tests;

public sealed class IdleTests : IAsyncDisposable
{
    private const string Server = "server";
    private const string Path = "/nappers/a";

    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(30);
    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["nappers"] = [Server] });

    private readonly InMemoryNetwork _network = new();
    private readonly InMemoryStore _store = new();
    private readonly EventLog _log = new();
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
    public async Task AnIdleActorStopsAndTheNextMessageStartsItAsItWas()
    {
        var napper = (await StartAsync(Server, Short)).Get(NapperMessage.Kind, "a");
        napper.Nudge();
        await _log.Reached($"{Path} stopping");

        napper.Nudge();

        Assert.Equal(2, (await napper.GetNudgesAsync(Cancellation)).Require());
        Assert.Equal([$"{Path} started", $"{Path} stopping", $"{Path} started"], _log.Entries.Take(3));
    }

    [Fact]
    public async Task AnActorWithATimerWaitsForItToTick()
    {
        var napper = (await StartAsync(Server, Short)).Get(NapperMessage.Kind, "a");

        napper.NudgeLater(300);
        await _log.Reached($"{Path} stopping");

        Assert.Contains("\"nudges\":1", _store[Path], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActorWithWorkWaitsForItsResult()
    {
        var napper = (await StartAsync(Server, Short)).Get(NapperMessage.Kind, "a");

        napper.NudgeAfterWork(300);
        await _log.Reached($"{Path} stopping");

        Assert.Contains("\"nudges\":1", _store[Path], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActorWithAChildIsNotIdle()
    {
        var napper = (await StartAsync(Server, Short)).Get(NapperMessage.Kind, "a");

        napper.StartChild();
        await Task.Delay(Short * 10, TimeProvider.System, Cancellation);

        Assert.Equal([$"{Path} started", $"{Path}/child started"], _log.Entries);
    }

    [Fact]
    public async Task NoMessageIsLostAndNoTwoRunTogetherHoweverOftenAnActorStops()
    {
        var idleness = TimeSpan.FromTicks(1);
        var here = (await StartAsync(Server, idleness)).Get(NapperMessage.Kind, "a");
        var there = (await StartAsync("client", idleness)).Get(NapperMessage.Kind, "a");

        await Task.WhenAll(Enumerable.Range(0, 6).Select(sender => Task.Run(() => NudgeAsync(sender < 3 ? here : there, sender % 3), Cancellation)));

        Assert.Equal(6 * 300, (await here.GetNudgesAsync(Cancellation)).Require());
        var lives = _log.Entries;
        Assert.InRange(lives.Count, 40, int.MaxValue);
        Assert.All(lives.Index(), life => Assert.Equal(life.Index % 2 == 0 ? $"{Path} started" : $"{Path} stopping", life.Item));
    }

    [Fact]
    public async Task OnlyAnActorServedByANodeCanStopWhenIdle()
    {
        await using var system = new ChannelActorSystem(TimeProvider.System, Ignored.Failure, _store);

        Assert.Throws<ArgumentException>(() => system.Spawn("a", () => new Napper(_log), new SpawnOptions { IdleTimeout = Short }));
    }

    private static async Task NudgeAsync(IActorRef<NapperMessage> napper, int way)
    {
        var random = new Random(way);
        for (var index = 0; index < 300; index++)
        {
            switch (way)
            {
                case 0:
                    Assert.IsType<TellOutcome.Accepted>(napper.Tell(new Nudge()));
                    break;
                case 1:
                    Assert.IsType<TellOutcome.Accepted>(await napper.TellAsync(new Nudge(), Cancellation));
                    break;
                default:
                    Assert.IsType<DeliveryOutcome.Handled>(await napper.DeliverAsync(new Nudge(), null, null, Cancellation));
                    break;
            }

            // About as long as the actor waits, so that many messages meet it stopping.
            if (random.Next(3) == 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(random.Next(1, 5)), TimeProvider.System, Cancellation);
            }
        }
    }

    private async Task<ActorNode> StartAsync(string name, TimeSpan idleness)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name, ActorFailed = Ignored.Failure }, Placement, _network, TimeProvider.System, _store);
        _nodes.Add(node);
        if (name == Server)
        {
            node.Serve(NapperMessage.Kind, _ => new Napper(_log), new SpawnOptions { IdleTimeout = idleness });
        }

        await node.StartAsync(Cancellation);
        return node;
    }
}
