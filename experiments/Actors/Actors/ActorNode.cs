using System.Security.Cryptography;
using System.Text;

namespace Meadowlark.Foundation.Actors;

/// <summary>A node, which reaches the others over a transport, and either shares all actors with them or owns those a fixed rule gives it.</summary>
public sealed class ActorNode : IActorNode
{
    private readonly NodeKinds _kinds = new();
    private readonly IActorTransport _transport;
    private readonly INodeStore? _store;
    private readonly IEventLog? _events;
    private readonly NodePlacement _placement;
    private readonly NodeLink _link;
    private readonly NodeReplies _replies;
    private readonly NodeWork _work;
    private readonly NodeSends _sends;
    private readonly NodeReminders _reminders;
    private readonly NodeName _name;
    private readonly NodeFeeds _feeds;
    private readonly ActorRuntime _runtime;
    private readonly Lazy<Task> _stopped;
    private IAsyncDisposable? _listening;
    private bool _started;

    /// <summary>
    /// Initializes a new instance of the <see cref="ActorNode"/> class that shares the actors of each kind with the other nodes
    /// that serve it. They find each other in the store. When one comes or goes, actors move: at once if it stops in order,
    /// or some 25 seconds after it was last heard of.
    /// </summary>
    /// <param name="options">The node's name and defaults.</param>
    /// <param name="backend">The way to the other nodes, and what they all share.</param>
    /// <param name="time">The clock actors read and waits are measured on.</param>
    public ActorNode(ActorNodeOptions options, ActorBackend backend, TimeProvider time)
        : this(options, NodePlacement.Shared(options.Name, backend.Store, time), backend.Transport, time, backend.Store, backend.Events)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ActorNode"/> class that owns the actors a fixed rule gives it, which are out of reach while it is down.</summary>
    /// <param name="options">The node's name and defaults.</param>
    /// <param name="placement">Which node owns each actor, the same on every node.</param>
    /// <param name="transport">The way to the other nodes.</param>
    /// <param name="time">The clock actors read and waits are measured on.</param>
    /// <param name="store">Where actors that keep their state keep it, shared by every node.</param>
    /// <param name="events">Where the events that actors publish, and are given, are kept, the same for every node.</param>
    public ActorNode(
        ActorNodeOptions options, IActorPlacement placement, IActorTransport transport, TimeProvider time, INodeStore? store = null, IEventLog? events = null)
        : this(options, NodePlacement.Fixed(options.Name, placement, time), transport, time, store, events)
    {
    }

    private ActorNode(ActorNodeOptions options, NodePlacement placement, IActorTransport transport, TimeProvider time, INodeStore? store, IEventLog? events)
    {
        if (options.Name.Length == 0 || !options.Name.All(each => char.IsAsciiLetterOrDigit(each) || each == '-'))
        {
            throw new ArgumentException($"Expected a node name of letters, digits and hyphens, but was given '{options.Name}'.", nameof(options));
        }

        _placement = placement;
        _transport = transport;
        _store = store;
        _events = events;
        _link = new NodeLink(options, transport, time);
        _replies = new NodeReplies(_link);
        _name = new NodeName(_link, store, placement);
        Actors = new NodeActors(link: _link, placement: placement, name: _name, kinds: _kinds, store: store, events: events);
        _work = new NodeWork(_link);
        _sends = new NodeSends(_work, Actors);
        _reminders = new NodeReminders(_work, Actors, time);
        _feeds = new NodeFeeds(work: _work, placement: placement, actors: Actors, log: events, store: store, time: time);
        _stopped = new Lazy<Task>(StopAsync);
        _runtime = new ActorRuntime(Time: time, Store: store, Node: new NodeServices(Sends: _sends, Reminders: _reminders, Replies: _replies, Marks: store, CanPublish: events is not null, CountDropped: _link.CountDropped, Follows: new NodeFollows(_link)), Failures: _link.Failures);
        _link.Own = new NodeReceiver(link: _link, placement: placement, name: _name, kinds: _kinds, replies: _replies).ReceiveAsync;
        placement.Changed = MoveActors;
    }

    /// <summary>Gets the actors of all nodes, as this one reaches them for what is saved.</summary>
    internal INodeActors Actors { get; }

    private string Name => _link.Options.Name;

    /// <inheritdoc/>
    public void Serve<TActor, TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : class, IActorRole<TMessage>
    {
        // Refused here rather than at its first message, whose sender may not wait to hear of it.
        if (_store is null && typeof(TActor).IsAssignableTo(typeof(IStateful)))
        {
            throw new InvalidOperationException($"'{kind.Name}' is served by {typeof(TActor).Name}, which keeps its state, so '{Name}' must be given an {nameof(INodeStore)}.");
        }

        if (_events is null && typeof(TActor).IsAssignableTo(typeof(IPublisher)))
        {
            throw new InvalidOperationException($"'{kind.Name}' is served by {typeof(TActor).Name}, which publishes events, so '{Name}' must be given an {nameof(IEventLog)}.");
        }

        if (TActor.Reads is { } reads)
        {
            AddFeed(kind, reads, options);
        }
        else if (kind is ProjectionKind<TMessage, TKey> || typeof(TMessage) == typeof(NoMessages))
        {
            throw new ArgumentException($"'{kind.Name}' is only ever given events, but {typeof(TActor).Name} does not say of which stream; have the factory's type be the actor's own class.", nameof(factory));
        }

        Add(kind, _link.Options.Build ?? BuildOf(typeof(TActor), typeof(TMessage)), factory, options);
    }

    /// <inheritdoc/>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Two nodes of one name would each run the same actors. This catches a slip. Of two that start at once, or one
        // that is frozen and does not answer, the claim below ends all but the last.
        if (await IsRunningAsync(cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException($"A node named '{Name}' is already running.");
        }

        // Before others can reach the node, and have its actors publish.
        await _feeds.PrepareAsync(cancellationToken).ConfigureAwait(false);
        _started = true;
        _link.IsStarted = true;
        await _name.ClaimAsync(_kinds.Builds, Replaced).ConfigureAwait(false);
        _listening = await _transport.ListenAsync(Name, _link.Own!, cancellationToken).ConfigureAwait(false); // Not null, as the constructor sets it.
        TellOthers();
        if (_store is not null)
        {
            _sends.RecoverAll();
        }

        _feeds.Start();
    }

    /// <summary>Counts the events that a projection's or reaction's kind has yet to be given, on whichever node it is read.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, which this node need not serve.</param>
    /// <param name="cancellationToken">Stops the count.</param>
    /// <returns>
    /// The count, or <see langword="null"/> if no node has yet started to serve the kind. When it is 0, the kind's actors have handled every
    /// event there was at the call.
    /// </returns>
    /// <exception cref="ArgumentException">The kind is given no events.</exception>
    public Task<ulong?> CountUnreadAsync<TMessage, TKey>(ActorKind<TMessage, TKey> kind, CancellationToken cancellationToken)
    {
        CheckIsGiven(kind);
        return _feeds.CountUnreadAsync(kind.Name, cancellationToken);
    }

    /// <summary>Waits until a projection or reaction has handled what an actor published.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind. To ask a projection something next, give the question itself <paramref name="after"/> instead.</param>
    /// <param name="after">The actor that publishes, once it has replied to what it was asked to do.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <param name="timeout">How long to wait at most, or <see langword="null"/> for the node's <see cref="ActorNodeOptions.ReplyTimeout"/>.</param>
    /// <returns>Whether every event the actor had saved at the call, and all published before those, are handled.</returns>
    /// <exception cref="ArgumentException">The kind is given no events.</exception>
    /// <exception cref="InvalidOperationException">The node has not started, or its fixed placement does not have the kind.</exception>
    public Task<CatchUpOutcome> CatchUpAsync<TMessage, TKey>(ActorKind<TMessage, TKey> kind, IActorRef after, CancellationToken cancellationToken, TimeSpan? timeout = null) =>
        CatchUpAsync(kind, after.Path, key: null, timeout, cancellationToken);

    /// <summary>Waits until a projection or reaction has handled every event that was published by now.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <param name="timeout">How long to wait at most, or <see langword="null"/> for the node's <see cref="ActorNodeOptions.ReplyTimeout"/>. Working a projection out from the first event may take longer.</param>
    /// <returns>Whether they are handled. What an actor did a moment ago may not be published yet: give that actor too to wait for it.</returns>
    /// <exception cref="ArgumentException">The kind is given no events.</exception>
    /// <exception cref="InvalidOperationException">The node has not started, or its fixed placement does not have the kind.</exception>
    public Task<CatchUpOutcome> CatchUpAsync<TMessage, TKey>(ActorKind<TMessage, TKey> kind, CancellationToken cancellationToken, TimeSpan? timeout = null) =>
        CatchUpAsync(kind, publisher: null, key: null, timeout, cancellationToken);

    /// <inheritdoc/>
    public IKeyedActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key) => Find(kind, kind.EncodeKey(key));

    /// <inheritdoc/>
    public IProjectionRef<TMessage> Get<TMessage, TKey>(ProjectionKind<TMessage, TKey> kind, TKey key) => new ProjectionRef<TMessage>(
        Find(kind, kind.EncodeKey(key)), (after, timeout, cancellationToken) => CatchUpAsync(kind, after, kind.EncodeKey(key), timeout, cancellationToken), _link.Options.ReplyTimeout, _link.Time);

    /// <summary>Gives the messages that a kind's actors, on any node, have set aside.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, which this node need not serve.</param>
    /// <returns>The messages, to list, and to try again or drop.</returns>
    public SetAsideReview<TMessage, TKey> SetAside<TMessage, TKey>(ActorKind<TMessage, TKey> kind) => new(
        kind, _store ?? throw new InvalidOperationException($"'{Name}' was given no {nameof(INodeStore)}, so its actors set nothing aside."), Actors);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => new(_stopped.Value);

    private IKeyedRef<TMessage> Find<TMessage>(ActorKind<TMessage> kind, string key)
    {
        var path = ActorPath.TopLevel(kind.Name).Child(key);

        // One that may move is found at each send, so even one that is here now is sent to as if it were not.
        if (_placement.IsMoving || !_placement.IsHere(path))
        {
            return new RemoteActorRef<TMessage>(kind: kind, path: path, placement: _placement, link: _link, replies: _replies);
        }

        return _kinds.Find(kind.Name) is ServedKind<TMessage> served
            ? served.Get(key)
            : throw new InvalidOperationException($"'{path}' is placed on this node, '{Name}', which does not serve '{kind.Name}'.");
    }

    private Task<CatchUpOutcome> CatchUpAsync<TMessage>(ActorKind<TMessage> kind, ActorPath? publisher, string? key, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        CheckIsGiven(kind);

        // Until then it knows of no other, and would say that none serves the kind.
        return _link.IsStarted
            ? _feeds.CatchUpAsync(kind.Name, publisher, key, timeout ?? _link.Options.ReplyTimeout, cancellationToken)
            : throw new InvalidOperationException($"'{Name}' has not started, so it cannot tell how far '{kind.Name}' is; await {nameof(StartAsync)} first.");
    }

    // That of a kind that only others serve cannot be told here.
    private void CheckIsGiven<TMessage>(ActorKind<TMessage> kind)
    {
        if (_kinds.Find(kind.Name) is not null && !_feeds.IsGiven(kind.Name))
        {
            throw new ArgumentException($"'{kind.Name}' is given no events, so it would never catch up.", nameof(kind));
        }
    }

    private async Task<bool> IsRunningAsync(CancellationToken cancellationToken)
    {
        var ping = WireFrame.Write(json => json.WriteBoolean(WireFrame.Ping, true));

        // Without a store there is no claim, so only an answer will do.
        using var limit = new CancellationTokenSource(_store is null ? Timeout.InfiniteTimeSpan : _link.Options.ReplyTimeout, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await _transport.RequestAsync(Name, ping, wait.Token).ConfigureAwait(false) is not null;
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    /// <summary>Has the other nodes see at once that this one came or went.</summary>
    private void TellOthers()
    {
        var changed = WireFrame.Write(json => json.WriteBoolean(WireFrame.NodesChanged, true));
        foreach (var other in _placement.Others)
        {
            _link.Send(other, changed);
        }
    }

    /// <summary>Lets go of the actors that are another node's now, and starts those with work to finish that are this one's.</summary>
    private void MoveActors()
    {
        _sends.DropMoved();
        _reminders.DropMoved();
        foreach (var (actor, stopped) in _kinds.StopMoved(_placement.IsHere))
        {
            _sends.HandOver(actor, stopped);
        }

        _work.TryAgainNow();

        // Before that, there is no other to take over from.
        if (_listening is not null)
        {
            _sends.RecoverAll();
        }
    }

    private void Replaced()
    {
        // Not awaited, as stopping waits for what calls this.
        _ = _stopped.Value;
        _link.Options.Replaced?.Invoke();
    }

    private async Task StopAsync()
    {
        _link.IsEnded = true;
        await _work.DisposeAsync().ConfigureAwait(false);
        if (_listening is not null)
        {
            await _listening.DisposeAsync().ConfigureAwait(false);
        }

        await _kinds.StopAsync().ConfigureAwait(false);
        await _name.DisposeAsync().ConfigureAwait(false);
        TellOthers();
        _link.Dispose();
    }

    // The compiler gives each assembly an ID that is the same only for the same code. The library's own is among them, as it writes
    // some of the JSON.
    private static string BuildOf(params ReadOnlySpan<Type> types)
    {
        var modules = new SortedSet<string>(StringComparer.Ordinal) { typeof(ActorNode).Module.ModuleVersionId.ToString("N") };
        foreach (var type in types)
        {
            modules.Add(type.Module.ModuleVersionId.ToString("N"));
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(string.Concat(modules))).AsSpan(0, 8));
    }

    private void AddFeed<TMessage, TKey>(ActorKind<TMessage, TKey> kind, EventReading reads, SpawnOptions? options)
    {
        if (options?.SetAsideAfter is not null)
        {
            throw new ArgumentException($"'{kind.Name}' is given events, which come in order, so none can be set aside; leave {nameof(SpawnOptions.SetAsideAfter)} out.", nameof(options));
        }

        if (reads is not EventReading<TKey> keyed)
        {
            throw new ArgumentException($"'{kind.Name}' is found by {typeof(TKey).Name}, which is not what the actor gives as the keys of an event.", nameof(kind));
        }

        _feeds.Add(new EventFeed(
            Kind: kind.Name,
            Reads: reads,
            KeysOf: given => [.. keyed.KeysOf(given).Select(kind.EncodeKey).Distinct(StringComparer.Ordinal)],
            Give: (key, given, command, cancellationToken) => Find(kind, key).GiveAsync(given, command, cancellationToken)));
    }

    private void Add<TMessage, TKey>(ActorKind<TMessage, TKey> kind, string build, Func<TKey, IActorRole<TMessage>> factory, SpawnOptions? options)
    {
        if (_started)
        {
            throw new InvalidOperationException($"'{Name}' has started, so '{kind.Name}' would have refused messages already; serve it first.");
        }

        _kinds.Add(kind.Name, build, new ServedKind<TMessage>(kind, Make, options ?? SpawnOptions.Default, _runtime));

        IActorRole<TMessage> Make(string key)
        {
            var actor = kind.DecodeKey(key) switch
            {
                DecodeOutcome<TKey>.Decoded decoded => factory(decoded.Message),
                DecodeOutcome<TKey>.Malformed malformed => throw new FormatException(malformed.Reason),
            };
            return actor is not IReactionHandler<TMessage> || _feeds.IsGiven(kind.Name)
                ? actor
                : throw new InvalidOperationException($"{actor.GetType().Name} reacts to events, but was served as {nameof(IActorRole<>)}, which does not say of which stream; have the factory's type be the actor's own class.");
        }
    }
}
