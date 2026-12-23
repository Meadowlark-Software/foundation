using System.Text;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;
using NATS.Client.KeyValueStore;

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
    private readonly TaskCompletionSource<(ActorPath Actor, Exception Error)> _failed = new();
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
            tally.Tell(new Add(1));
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

    [Fact]
    public async Task ANodeThatRestartsHasItsActorsAsTheyWereAndHandlesNoCommandAgain()
    {
        var (stream, inbox) = await CreateStreamAsync();
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new Add(5)));
        var server = await StartServerAsync();
        await StartInboxAsync(server, inbox);
        await AcknowledgedAsync(stream, inbox);
        await server.DisposeAsync();

        // A consumer of another name is given the stream from its start, as one whose acknowledgments were lost would be.
        var again = inbox with { Consumer = "again" };
        server = await StartServerAsync();
        await StartInboxAsync(server, again);
        await PublishAsync(stream, "a", TallyMessage.Kind.Encode(new Add(1)));

        await ReachedAsync(server.Get(TallyMessage.Kind, "a"), 6);
        await AcknowledgedAsync(stream, again);
        Assert.Equal(6, (await server.Get(TallyMessage.Kind, "a").GetTotalAsync(Cancellation)).Require());
    }

    [Fact]
    public async Task TheStoreRefusesASaveFromAnOldRevision()
    {
        var store = await OpenStoreAsync();
        var actor = (await StartServerAsync()).Get(TallyMessage.Kind, "a").Path;
        Assert.Null(await store.LoadAsync(actor));

        var first = await store.SaveAsync(actor, "1"u8.ToArray(), 0);
        Assert.NotNull(first);
        Assert.Null(await store.SaveAsync(actor, "2"u8.ToArray(), 0));
        var second = await store.SaveAsync(actor, "3"u8.ToArray(), first.Value);
        Assert.NotNull(second);
        Assert.Null(await store.SaveAsync(actor, "4"u8.ToArray(), first.Value));

        var stored = await store.LoadAsync(actor);
        Assert.Equal("3"u8.ToArray(), stored?.Json);
        Assert.Equal(second, stored?.Revision);
    }

    [Fact]
    public async Task TheStoreDeletesOnlyTheRevisionAndTheMarkItIsGiven()
    {
        var store = await OpenStoreAsync();
        var actor = (await StartServerAsync()).Get(TallyMessage.Kind, "a").Path;
        var first = (await store.SaveAsync(actor, "1"u8.ToArray(), 0)).GetValueOrDefault();
        var second = (await store.SaveAsync(actor, "2"u8.ToArray(), first)).GetValueOrDefault();

        Assert.Null(await store.DeleteAsync(actor, first));
        Assert.Equal(second, (await store.LoadAsync(actor))?.Revision);
        var deletion = (await store.DeleteAsync(actor, second)).GetValueOrDefault();
        Assert.Equal(new StoredState(null, deletion), await store.LoadAsync(actor));
        Assert.Null(await store.SaveAsync(actor, "3"u8.ToArray(), second));

        // As a copy that was frozen since before the first save would.
        Assert.Null(await store.SaveAsync(actor, "3"u8.ToArray(), 0));
        Assert.NotNull(await store.SaveAsync(actor, "3"u8.ToArray(), deletion));

        var old = await store.MarkAsync(actor);
        var mark = await store.MarkAsync(actor);
        await store.UnmarkAsync(actor, old);
        Assert.Equal(["a"], await store.ListMarkedAsync("tallies", Cancellation).ToListAsync(Cancellation));
        await store.UnmarkAsync(actor, mark);
        Assert.Empty(await store.ListMarkedAsync("tallies", Cancellation).ToListAsync(Cancellation));
    }

    [Fact]
    public async Task TheStoreRenewsAndReleasesOnlyTheClaimItIsGiven()
    {
        var store = await OpenStoreAsync();
        var claim = new NodeClaim(Node: "bank-1", Run: "a", Kinds: ["accounts", "tallies"], Revision: 0);
        var other = claim with { Run = "b", Kinds = [] };

        claim = claim with { Revision = await store.ClaimAsync(claim) };
        claim = claim with { Revision = (await store.RenewAsync(claim)).GetValueOrDefault() };
        var listed = Assert.Single(await store.ListAsync(Cancellation));
        Assert.Equal(("bank-1", "a", claim.Revision), (listed.Node, listed.Run, listed.Revision));
        Assert.Equal(["accounts", "tallies"], listed.Kinds);

        other = other with { Revision = await store.ClaimAsync(other) };
        Assert.Null(await store.RenewAsync(claim));
        Assert.False(await store.ReleaseAsync(claim));
        Assert.Empty(Assert.Single(await store.ListAsync(Cancellation)).Kinds);
        Assert.True(await store.ReleaseAsync(other));
        Assert.Empty(await store.ListAsync(Cancellation));
        Assert.Null(await store.RenewAsync(other));
    }

    [Fact]
    public async Task ActorsWhoseKeysABucketDoesNotAllowAreKeptApart()
    {
        var store = await OpenStoreAsync();
        var server = await StartServerAsync();
        string[] keys = ["a.b", "a=2Eb", "a b", "é", ".", "*"];

        foreach (var key in keys)
        {
            Assert.NotNull(await store.SaveAsync(server.Get(TallyMessage.Kind, key).Path, Encoding.UTF8.GetBytes(key), 0));
            await store.MarkAsync(server.Get(TallyMessage.Kind, key).Path);
        }

        foreach (var key in keys)
        {
            Assert.Equal(key, Encoding.UTF8.GetString((await store.LoadAsync(server.Get(TallyMessage.Kind, key).Path))?.Json ?? []));
        }

        var listed = new List<string>();
        await foreach (var key in store.ListMarkedAsync("tallies", Cancellation))
        {
            listed.Add(key);
        }

        Assert.Equal(keys.Order(StringComparer.Ordinal), listed.Order(StringComparer.Ordinal));
        await foreach (var key in store.ListMarkedAsync("others", Cancellation))
        {
            Assert.Fail($"Listed {key} of another kind.");
        }
    }

    [Fact]
    public async Task AnActorWhoseSavedStateCannotBeReadIsReported()
    {
        var tally = (await StartServerAsync()).Get(TallyMessage.Kind, "a");
        await (await OpenStoreAsync()).SaveAsync(tally.Path, "nonsense"u8.ToArray(), 0);

        _ = await tally.DeliverAsync(new Add(1), null, null, Cancellation);

        Assert.Equal(tally.Path, (await _failed.Task.WaitAsync(Cancellation)).Actor);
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

    private Task<NatsActorStore> OpenStoreAsync() =>
        NatsActorStore.OpenAsync(Connect(), new NatsKVConfig(_prefix) { Storage = NatsKVStorageType.Memory }, Cancellation);

    private NatsConnection Connect()
    {
        var nats = new NatsConnection(new NatsOpts { Url = _server.Url });
        _opened.Add(nats);
        return nats;
    }

    private async Task<ActorNode> StartAsync(string name, Action<ActorNode>? serve = null)
    {
        var options = new ActorNodeOptions { Name = name, ActorFailed = (actor, error) => _failed.TrySetResult((actor, error)) };
        var transport = new NatsActorTransport(Connect(), _prefix);
        var node = new ActorNode(options, Placement, transport, TimeProvider.System, await OpenStoreAsync());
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
