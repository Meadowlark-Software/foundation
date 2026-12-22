using System.Text;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Meadowlark.Foundation.Actors.Nats.Tests;

public sealed class NatsTests : IAsyncDisposable
{
    private const string Server = "server";
    private const string Client = "client";

    private static readonly RendezvousPlacement Placement = new(new Dictionary<string, IReadOnlyList<string>> { ["tallies"] = [Server] });

    // Resume keeps the actor's count when a handler throws.
    private static readonly SpawnOptions Resuming = new() { Supervision = (_, _) => new SupervisorDirective.Resume() };

    // Its own subjects per test, as tests share the server.
    private readonly string _prefix = $"t{Guid.NewGuid():N}";
    private readonly NatsServer _server;
    private readonly List<IAsyncDisposable> _opened = [];

    public NatsTests(NatsServer server)
    {
        _server = server;
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        foreach (var opened in Enumerable.Reverse(_opened))
        {
            await opened.DisposeAsync();
        }
    }

    [Fact]
    public async Task NodesOnSeparateConnectionsShareActors()
    {
        await StartServerAsync();
        var tally = (await StartAsync(Client)).Get(TallyMessage.Kind, "a");

        for (var each = 0; each < 100; each++)
        {
            tally.Add(1);
        }

        Assert.Equal(100, (await tally.GetTotalAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task AnActorOnANodeThatIsDownIsUnreachableAtOnce()
    {
        var tally = (await StartAsync(Client)).Get(TallyMessage.Kind, "a");

        var told = await tally.TellAsync(new Add(1), Cancellation);

        Assert.Equal(new TellOutcome.Unreachable(Server), told);
    }

    [Fact]
    public async Task ASecondNodeOfOneNameDoesNotStart()
    {
        await StartServerAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(StartServerAsync);
    }

    [Fact]
    public async Task ACommandPublishedWhileTheNodeIsDownIsHandledOnceItStarts()
    {
        var (stream, inbox) = await CreateStreamAsync();
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new Add(5)));

        var server = await StartServerAsync();
        await StartInboxAsync(server, inbox);

        await ReachedAsync(server.Get(TallyMessage.Kind, "a"), 5);
        await AcknowledgedAsync(stream, inbox);
    }

    [Fact]
    public async Task ACommandWhoseHandlerFailsIsGivenAgainBeforeTheNext()
    {
        var (stream, inbox) = await CreateStreamAsync();
        var server = await StartServerAsync();
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new AddOnSecondTry(5)));
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new Add(1)));

        await StartInboxAsync(server, inbox);

        await AcknowledgedAsync(stream, inbox);
        Assert.Equal(6, (await server.Get(TallyMessage.Kind, "a").GetTotalAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task ACommandThatCannotBeReadDoesNotHoldUpTheNext()
    {
        var (stream, inbox) = await CreateStreamAsync();
        var server = await StartServerAsync();
        await PublishAsync(stream, "a", Encoding.UTF8.GetBytes("nonsense"));
        await PublishAsync(stream, "a/b", TallyMessage.Kind.Encode(new Add(1)));
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new Add(2)));

        await StartInboxAsync(server, inbox);

        await ReachedAsync(server.Get(TallyMessage.Kind, "a"), 2);
        await AcknowledgedAsync(stream, inbox);
    }

    [Fact]
    public async Task ACommandReachesAnActorOnAnotherNode()
    {
        var (stream, inbox) = await CreateStreamAsync();
        var server = await StartServerAsync();
        var client = await StartAsync(Client);
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new Add(3)));

        await StartInboxAsync(client, inbox);

        await AcknowledgedAsync(stream, inbox);
        Assert.Equal(3, (await server.Get(TallyMessage.Kind, "a").GetTotalAsync(Cancellation)).Require());
    }

    private static async Task ReachedAsync(IActorRef<TallyMessage> tally, int expected)
    {
        while ((await tally.GetTotalAsync(Cancellation)).Require() != expected)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), TimeProvider.System, Cancellation);
        }
    }

    private static async Task AcknowledgedAsync(NatsJSContext stream, CommandInboxOptions inbox)
    {
        while (true)
        {
            var consumer = (await stream.GetConsumerAsync(inbox.Stream, inbox.Consumer, Cancellation)).Info;
            if (consumer is { NumPending: 0, NumAckPending: 0 })
            {
                return;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(20), TimeProvider.System, Cancellation);
        }
    }

    private NatsConnection Connect()
    {
        var nats = new NatsConnection(new NatsOpts { Url = _server.Url });
        _opened.Add(nats);
        return nats;
    }

    private async Task<ActorNode> StartAsync(string name, Action<ActorNode>? serve = null)
    {
        var node = new ActorNode(new ActorNodeOptions { Name = name }, Placement, new NatsActorTransport(Connect(), _prefix), TimeProvider.System);
        _opened.Add(node);
        serve?.Invoke(node);
        await node.StartAsync(Cancellation);
        return node;
    }

    private Task<ActorNode> StartServerAsync() => StartAsync(Server, node => node.Serve(TallyMessage.Kind, _ => new Tally(), Resuming));

    private async Task<(NatsJSContext Stream, CommandInboxOptions Inbox)> CreateStreamAsync()
    {
        var stream = new NatsJSContext(Connect());
        await stream.CreateStreamAsync(new StreamConfig(_prefix, [$"{_prefix}-commands.*"]), Cancellation);
        return (stream, new CommandInboxOptions
        {
            Stream = _prefix,
            SubjectPrefix = $"{_prefix}-commands",
            Consumer = "tallies",
            RetryDelay = TimeSpan.FromMilliseconds(50),
        });
    }

    private async Task PublishAsync(NatsJSContext stream, string key, byte[] command) =>
        (await stream.PublishAsync($"{_prefix}-commands.{key}", command, cancellationToken: Cancellation)).EnsureSuccess();

    private async Task StartInboxAsync(IActorNode node, CommandInboxOptions options) =>
        _opened.Add(await CommandInbox.StartAsync(Connect(), node, TallyMessage.Kind, options, Cancellation));
}
