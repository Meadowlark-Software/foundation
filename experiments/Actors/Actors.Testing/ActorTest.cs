using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// Runs actors for a test under the conditions that are rare elsewhere, so that a test of what an actor does also finds
/// what it would lose or do twice.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Each actor lives on a node of its own, so every message, reply and state crosses as JSON.</item>
/// <item>An actor that keeps its state starts again after each message, unless it has a timer, a child, a watch or work.</item>
/// <item>
/// Each durable message, sent by a saved actor or given a <see cref="CommandId"/>, is handled again after a save that is
/// refused, after one whose answer is lost, and once more when it is done.
/// </item>
/// <item>The reply to a request that such an actor sent is handled again after a save that is refused, too.</item>
/// <item>A reminder set with <c>Remind</c> is handled again after a save that is refused, too, once the test's clock is past it.</item>
/// <item>An event that is published reaches each projection and reaction of its stream, and is handled again as a durable message is.</item>
/// <item>Once all is handled, each projection is worked out again from the first event, and must come out the same.</item>
/// <item>One of those whose handler throws is tried again at once, as a node would after a while.</item>
/// </list>
/// The same happens each time, with nothing left to chance. A message that is only told or asked arrives once, as losing it
/// would fail a test of an actor that is right.
/// </remarks>
public sealed class ActorTest : IActors, IActorHost, IAsyncDisposable
{
    private const string Tester = "test";

    private static readonly CommandId Nothing = new(string.Empty, 0);

    private readonly ConcurrentDictionary<string, Lazy<Task<ActorNode>>> _nodes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, Action<ActorNode>> _kinds = new(StringComparer.Ordinal);
    private readonly TestPlacement _placement = new();
    private readonly TestStore _store;
    private readonly TestFailures _failures = new();
    private readonly TestEventLog _log = new();
    private readonly ConcurrentBag<Func<CancellationToken, Task<ulong?>>> _unread = [];
    private readonly ConcurrentBag<Func<IReadOnlyList<ActorFailure>>> _rebuilds = [];

    // Those already told, as they would come out otherwise for good.
    private readonly HashSet<ActorPath> _rebuiltOtherwise = [];
    private readonly TestNetwork _network;
    private readonly TimeProvider _time;
    private readonly ActorNode _tester;

    /// <summary>Initializes a new instance of the <see cref="ActorTest"/> class.</summary>
    /// <param name="time">The clock the actors read and waits are measured on, or <see langword="null"/> for the real one.</param>
    public ActorTest(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _store = new TestStore(_time);
        _network = new TestNetwork(_placement, _store, _failures, StartAsync);
        _tester = Make(Tester);

        // At once, as the test's transport does not wait, so that the test need not start it.
        _ = StartAsync(Tester);
    }

    /// <summary>
    /// Serves a kind, starting each of its actors at the first message to its key. A reaction is given what is published from now on, and a
    /// projection what was before, too.
    /// </summary>
    /// <typeparam name="TActor">The actor's class.</typeparam>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="factory">Makes the actor of a key. It is called after each message, not once.</param>
    /// <param name="options">Each actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    public void Serve<TActor, TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : class, IActorRole<TMessage> => Serve(kind, (_, key) => factory(key), options);

    /// <summary>Serves a kind whose actors ask others, as the other <c>Serve</c> does.</summary>
    /// <typeparam name="TActor">The actor's class.</typeparam>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="factory">Makes the actor of a key, given the node it finds others on. It is called after each message, not once.</param>
    /// <param name="options">Each actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    public void Serve<TActor, TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<IActorNode, TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : class, IActorRole<TMessage>
    {
        var hostile = (options ?? SpawnOptions.Default) with
        {
            RestartsAfterEachMessage = true,
            Failing = _failures.Fail,
        };
        Add(kind.Name, node => node.Serve(kind, key => factory(node, key), hostile));
        if (TActor.Reads is not EventReading<TKey> reads)
        {
            return;
        }

        // Saved now, as the reader itself looks for the end only once it runs, by when the test may have published. The store does it at once.
        var end = _log.EndOf(reads.Stream);
        _ = new FeedPosition(Stream: reads.Stream, Log: end.Log, Read: reads.IsFromTheFirst ? 0 : end.Last, Revision: 0).SaveAsync(_store, kind.Name);
        _unread.Add(cancellationToken => _tester.CountUnreadAsync(kind, cancellationToken));
        if (reads.IsFromTheFirst)
        {
            _rebuilds.Add(() => Rebuild.Compare(kind, reads, key => (IProjection)factory(_tester, key), _log.All(reads.Stream), _store.StatesOf(kind.Name)));
        }

        _ = StartAsync(_placement.OwnerOf(kind.Name, FeedReader.Key));
    }

    /// <summary>Publishes an event, as an actor that the test does not serve would, at the time of the test's clock.</summary>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TKey">What an event is about.</typeparam>
    /// <param name="stream">The stream.</param>
    /// <param name="key">What this one is about.</param>
    /// <param name="published">The event.</param>
    public void Publish<TEvent, TKey>(EventStream<TEvent, TKey> stream, TKey key, TEvent published) =>
        _log.Add(stream.Name, stream.EncodeKey(key), stream.Encode(published), _time.GetUtcNow());

    /// <summary>Publishes an event as an earlier version of the program wrote it, to test that it can still be read.</summary>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TKey">What an event is about.</typeparam>
    /// <param name="stream">The stream.</param>
    /// <param name="key">What this one is about.</param>
    /// <param name="json">The event's JSON, such as <c>{"OrderConfirmed":{"total":5}}</c>.</param>
    public void Restore<TEvent, TKey>(EventStream<TEvent, TKey> stream, TKey key, string json) =>
        _log.Add(stream.Name, stream.EncodeKey(key), System.Text.Encoding.UTF8.GetBytes(json), _time.GetUtcNow());

    /// <summary>Keeps a state as an earlier version of the program saved it, to test that it can still be read.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind. For a projection, restore its events instead, as its state is worked out again from them.</param>
    /// <param name="key">The key of an actor that was given no message yet.</param>
    /// <param name="json">The state's JSON, such as <c>{"balance":5}</c>.</param>
    /// <exception cref="InvalidOperationException">The actor has a state already.</exception>
    public void Restore<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key, string json) =>
        _store.Restore(ActorPath.TopLevel(kind.Name).Child(kind.EncodeKey(key)), json);

    /// <summary>Gets what was published to a stream, such as after <see cref="SettleAsync"/>.</summary>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TKey">What an event is about.</typeparam>
    /// <param name="stream">The stream.</param>
    /// <returns>The events, in order.</returns>
    public IReadOnlyList<TEvent> Published<TEvent, TKey>(EventStream<TEvent, TKey> stream) => [.. _log.All(stream.Name).Select(each => stream.Decode(each.Json) switch
    {
        DecodeOutcome<TEvent>.Decoded decoded => decoded.Message,
        DecodeOutcome<TEvent>.Malformed malformed => throw new FormatException(malformed.Reason),
    })];

    /// <summary>Gets the address of an actor, as another process would.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, already served.</param>
    /// <param name="key">The actor's key, not empty and without <c>/</c>.</param>
    /// <returns>The address.</returns>
    public IKeyedActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key)
    {
        CheckIsServed(kind);
        return _tester.Get(kind, key);
    }

    /// <summary>Gets the address of a projection, as another process would. A question <c>after:</c> an actor waits until all that was published is handled.</summary>
    /// <typeparam name="TMessage">The questions it answers.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, already served.</param>
    /// <param name="key">The projection's key, not empty and without <c>/</c>.</param>
    /// <returns>The address.</returns>
    public IProjectionRef<TMessage> Get<TMessage, TKey>(ProjectionKind<TMessage, TKey> kind, TKey key)
    {
        CheckIsServed(kind);
        return new ProjectionRef<TMessage>(
            _tester.Get((ActorKind<TMessage, TKey>)kind, key), (_, _, cancellationToken) => CatchUpAsync(cancellationToken), ActorNodeOptions.DefaultReplyTimeout, _time);
    }

    /// <summary>Has the next save of an actor fail, as when its store is down, which undoes what the handler did.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="key">The actor's key.</param>
    public void FailNextSave<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key) =>
        _store.FailNextSave(ActorPath.TopLevel(kind.Name).Child(kind.EncodeKey(key)));

    /// <summary>
    /// Waits until every message sent has been handled, and those its handler sent, and so on, every event published has been given to who reads it, and every reminder that
    /// is due by the test's clock. It does not wait for a timer, for work given to <c>Run</c>, or for what an actor tells itself. A handler may throw on a message that is tried again,
    /// if it then handles it.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait, which has no end while actors go on sending.</param>
    /// <returns>A task that completes when all is handled.</returns>
    /// <exception cref="AggregateException">A handler threw, ten times where the message is tried again, a message was lost, or a projection came out otherwise when worked out again.</exception>
    public async Task SettleAsync(CancellationToken cancellationToken)
    {
        if (await TakeFailuresAsync(cancellationToken).ConfigureAwait(false) is { Count: > 0 } failures)
        {
            throw new AggregateException(
                $"Failed: {string.Join(", ", failures.Select(failure => $"'{failure.Actor}'"))}.", failures.Select(failure => failure.Error));
        }
    }

    /// <summary>
    /// Waits as <see cref="SettleAsync"/> does, or until something fails, for a test that expects a failure. Those it takes
    /// no longer fail <see cref="SettleAsync"/>.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The failures, of which there are none if all was handled.</returns>
    public async Task<IReadOnlyList<ActorFailure>> TakeFailuresAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            var carried = _network.Carried;
            foreach (var (name, node) in _nodes)
            {
                // Forgetting a message never sent changes nothing, and is done only after what was sent before it.
                if (_placement.ActorOn(name) is { Name: not FeedReader.Key } actor)
                {
                    var each = await node.Value.ConfigureAwait(false);
                    await each.Actors.ForgetAsync(actor, Nothing, SentAnswer.None).WaitAsync(cancellationToken).ConfigureAwait(false);
                }
            }

            // What is carried is looked at last, as giving an event has more sent.
            var isSettled = _network.IsQuiet && !_store.HasUnsent && await IsAllReadAsync(cancellationToken).ConfigureAwait(false)
                && _network.IsQuiet && !_store.HasUnsent && _network.Carried == carried;
            if (_failures.Take(isSettled) is var failures && (failures.Count > 0 || isSettled))
            {
                return failures.Count > 0 ? failures : RebuildAll();
            }

            // On the real clock, as a test's own may stand still.
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        foreach (var node in _nodes.Values)
        {
            await (await node.Value.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
        }

        await _tester.DisposeAsync().ConfigureAwait(false);
    }

    private List<ActorFailure> RebuildAll()
    {
        var failures = new List<ActorFailure>();
        foreach (var rebuild in _rebuilds)
        {
            failures.AddRange(rebuild().Where(failure => _rebuiltOtherwise.Add(failure.Actor)));
        }

        return failures;
    }

    private async Task<bool> IsAllReadAsync(CancellationToken cancellationToken)
    {
        foreach (var count in _unread)
        {
            if (await count(cancellationToken).ConfigureAwait(false) > 0)
            {
                return false;
            }
        }

        return true;
    }

    // On the real clock, as a test's own may stand still.
    private async Task<CatchUpOutcome> CatchUpAsync(CancellationToken cancellationToken)
    {
        while (_store.HasUnsent || !await IsAllReadAsync(cancellationToken).ConfigureAwait(false))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, cancellationToken).ConfigureAwait(false);
        }

        return new CatchUpOutcome.CaughtUp();
    }

    private void CheckIsServed<TMessage>(ActorKind<TMessage> kind)
    {
        if (!_kinds.ContainsKey(kind.Name))
        {
            throw new InvalidOperationException($"'{kind.Name}' is not served; call {nameof(Serve)} first.");
        }
    }

    private void Add(string kind, Action<ActorNode> serve)
    {
        if (!_kinds.TryAdd(kind, serve))
        {
            throw new InvalidOperationException($"'{kind}' is already served.");
        }
    }

    private ActorNode Make(string name) => new(
        options: new ActorNodeOptions { Name = name, ActorFailed = _failures.Add, FirstRetryDelay = TimeSpan.Zero },
        placement: _placement,
        transport: new TestTransport(_network, name),
        time: _time,
        store: _store,
        events: _log);

    private Task<ActorNode> StartAsync(string name) => _nodes.GetOrAdd(name, each => new Lazy<Task<ActorNode>>(() => MakeAndStartAsync(each))).Value;

    private async Task<ActorNode> MakeAndStartAsync(string name)
    {
        // The tester serves nothing, but listens for replies.
        var node = name == Tester ? _tester : Make(name);
        if (_placement.ActorOn(name) is { } actor && _kinds.TryGetValue(actor.Parent?.Name ?? string.Empty, out var serve))
        {
            serve(node);
        }

        await node.StartAsync(CancellationToken.None).ConfigureAwait(false);
        return node;
    }
}
