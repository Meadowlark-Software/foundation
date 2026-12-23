namespace Meadowlark.Foundation.Actors;

/// <summary>A node, which reaches the others over a transport, and either shares all actors with them or owns those a fixed rule gives it.</summary>
public sealed class ActorNode : IActorNode
{
    private readonly NodeKinds _kinds = new();
    private readonly IActorTransport _transport;
    private readonly INodeStore? _store;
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
    /// <param name="transport">The way to the other nodes.</param>
    /// <param name="time">The clock actors read and waits are measured on.</param>
    /// <param name="store">Where actors that keep their state keep it, and nodes find each other, shared by every node.</param>
    public ActorNode(ActorNodeOptions options, IActorTransport transport, TimeProvider time, INodeStore store)
        : this(options, NodePlacement.Shared(options.Name, store, time), transport, time, store)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ActorNode"/> class that owns the actors a fixed rule gives it, which are out of reach while it is down.</summary>
    /// <param name="options">The node's name and defaults.</param>
    /// <param name="placement">Which node owns each actor, the same on every node.</param>
    /// <param name="transport">The way to the other nodes.</param>
    /// <param name="time">The clock actors read and waits are measured on.</param>
    /// <param name="store">Where actors that keep their state keep it, shared by every node.</param>
    public ActorNode(ActorNodeOptions options, IActorPlacement placement, IActorTransport transport, TimeProvider time, INodeStore? store = null)
        : this(options, NodePlacement.Fixed(options.Name, placement, time), transport, time, store)
    {
    }

    private ActorNode(ActorNodeOptions options, NodePlacement placement, IActorTransport transport, TimeProvider time, INodeStore? store)
    {
        if (options.Name.Length == 0 || !options.Name.All(each => char.IsAsciiLetterOrDigit(each) || each == '-'))
        {
            throw new ArgumentException($"Expected a node name of letters, digits and hyphens, but was given '{options.Name}'.", nameof(options));
        }

        _placement = placement;
        _transport = transport;
        _store = store;
        _link = new NodeLink(options, transport, time);
        _replies = new NodeReplies(_link);
        _name = new NodeName(_link, store, placement);
        Actors = new NodeActors(link: _link, placement: placement, name: _name, kinds: _kinds, store: store);
        _work = new NodeWork(_link);
        _sends = new NodeSends(_work, Actors);
        _reminders = new NodeReminders(_work, Actors, time);
        _feeds = new NodeFeeds(work: _work, placement: placement, actors: Actors, log: options.Events, store: store, time: time);
        _stopped = new Lazy<Task>(StopAsync);
        _runtime = new ActorRuntime(Time: time, Store: store, Node: new NodeServices(Sends: _sends, Reminders: _reminders, Replies: _replies, Marks: store, CanPublish: options.Events is not null, CountDropped: _link.CountDropped), Failures: _link.Failures);
        _link.Own = new NodeReceiver(link: _link, placement: placement, name: _name, kinds: _kinds, replies: _replies).ReceiveAsync;
        placement.Changed = MoveActors;
    }

    /// <summary>Gets the actors of all nodes, as this one reaches them for what is saved.</summary>
    internal INodeActors Actors { get; }

    private string Name => _link.Options.Name;

    /// <inheritdoc/>
    public void Serve<TActor, TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : class, IActor<TMessage>
    {
        if (kind.Stream is not null)
        {
            // It would run, and never be given one.
            throw new ArgumentException($"'{kind.Name}' is given the events of '{kind.Stream}'; pass that stream to {nameof(Serve)} too.", nameof(kind));
        }

        // Refused here rather than at its first message, whose sender may not wait to hear of it.
        if (_store is null && typeof(TActor).IsAssignableTo(typeof(IStateful)))
        {
            throw new InvalidOperationException($"'{kind.Name}' is served by {typeof(TActor).Name}, which keeps its state, so '{Name}' must be given an {nameof(INodeStore)}.");
        }

        if (_link.Options.Events is null && typeof(TActor).IsAssignableTo(typeof(IPublisher)))
        {
            throw new InvalidOperationException($"'{kind.Name}' is served by {typeof(TActor).Name}, which publishes events, so '{Name}' must be given an {nameof(IEventLog)}, as {nameof(ActorNodeOptions)}.{nameof(ActorNodeOptions.Events)}.");
        }

        Add(kind, factory, options);
    }

    /// <inheritdoc/>
    public void Serve<TActor, TMessage, TKey, TEvent, TAbout>(
        ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : IActor<TMessage>, IEventReader<TEvent, TAbout, TKey, TMessage>
    {
        if (options?.SetAsideAfter is not null)
        {
            throw new ArgumentException($"'{kind.Name}' is given events, which come in order, so none can be set aside; leave {nameof(SpawnOptions.SetAsideAfter)} out.", nameof(options));
        }

        _feeds.Add(new EventFeed<TActor, TMessage, TKey, TEvent, TAbout>(kind, stream, key => Find(kind, key)));
        Add(kind, key => factory(key), options);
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
        await _name.ClaimAsync(_kinds.Names, Replaced).ConfigureAwait(false);
        _listening = await _transport.ListenAsync(Name, _link.Own!, cancellationToken).ConfigureAwait(false); // Not null, as the constructor sets it.
        TellOthers();
        if (_store is not null)
        {
            _sends.RecoverAll();
        }

        _feeds.Start();
    }

    /// <summary>Counts the events that a kind has yet to be given, on whichever node it is read.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TAbout">What an event is about.</typeparam>
    /// <param name="kind">The kind, which this node need not serve.</param>
    /// <param name="stream">The stream.</param>
    /// <param name="cancellationToken">Stops the count.</param>
    /// <returns>The count. When it is 0, the kind's actors have handled every event there was at the call.</returns>
    public Task<ulong> CountUnreadAsync<TMessage, TKey, TEvent, TAbout>(ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, CancellationToken cancellationToken) =>
        _feeds.CountUnreadAsync(kind.Name, stream.Name, cancellationToken);

    /// <summary>Waits until a projection includes what an actor did, so that a question asked next is answered with it.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TAbout">What an event is about.</typeparam>
    /// <typeparam name="TPublisher">The other actor's protocol.</typeparam>
    /// <param name="kind">The projection's kind, or a reaction's.</param>
    /// <param name="stream">The stream it reads.</param>
    /// <param name="after">The actor that publishes, once it has replied to what it was asked to do.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <param name="timeout">How long to wait at most, or <see langword="null"/> for the node's <see cref="ActorNodeOptions.ReplyTimeout"/>.</param>
    /// <returns>Whether every event the actor had saved at the call, and all published before those, are handled.</returns>
    /// <exception cref="ArgumentException">The kind does not read the stream.</exception>
    /// <exception cref="InvalidOperationException">The node has not started, or its fixed placement does not have the kind.</exception>
    public Task<CatchUpOutcome> CatchUpAsync<TMessage, TKey, TEvent, TAbout, TPublisher>(
        ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, IActorRef<TPublisher> after, CancellationToken cancellationToken, TimeSpan? timeout = null) =>
        CatchUpAsync(kind, stream, after.Path, timeout, cancellationToken);

    /// <summary>Waits until a kind has handled every event that was published by now.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TAbout">What an event is about.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="stream">The stream it reads.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <param name="timeout">How long to wait at most, or <see langword="null"/> for the node's <see cref="ActorNodeOptions.ReplyTimeout"/>. Working a projection out from the first event may take longer.</param>
    /// <returns>Whether they are handled. What an actor did a moment ago may not be published yet: give that actor too to wait for it.</returns>
    /// <exception cref="ArgumentException">The kind does not read the stream.</exception>
    /// <exception cref="InvalidOperationException">The node has not started, or its fixed placement does not have the kind.</exception>
    public Task<CatchUpOutcome> CatchUpAsync<TMessage, TKey, TEvent, TAbout>(
        ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, CancellationToken cancellationToken, TimeSpan? timeout = null) =>
        CatchUpAsync(kind, stream, publisher: null, timeout, cancellationToken);

    /// <inheritdoc/>
    public IActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key) => Find(kind, key);

    /// <summary>Gives the messages that a kind's actors, on any node, have set aside.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, which this node need not serve.</param>
    /// <returns>The messages, to list, and to try again or drop.</returns>
    public SetAsideReview<TMessage, TKey> SetAside<TMessage, TKey>(ActorKind<TMessage, TKey> kind) => new(
        kind, _store ?? throw new InvalidOperationException($"'{Name}' was given no {nameof(INodeStore)}, so its actors set nothing aside."), Actors);

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => new(_stopped.Value);

    private IKeyedRef<TMessage> Find<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key)
    {
        var name = kind.EncodeKey(key);
        var path = ActorPath.TopLevel(kind.Name).Child(name);

        // One that may move is found at each send, so even one that is here now is sent to as if it were not.
        if (_placement.IsMoving || !_placement.IsHere(path))
        {
            return new RemoteActorRef<TMessage>(kind: kind, path: path, placement: _placement, link: _link, replies: _replies);
        }

        return _kinds.Find(kind.Name) is ServedKind<TMessage> served
            ? served.Get(name)
            : throw new InvalidOperationException($"'{path}' is placed on this node, '{Name}', which does not serve '{kind.Name}'.");
    }

    private Task<CatchUpOutcome> CatchUpAsync<TMessage, TKey, TEvent, TAbout>(
        ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, ActorPath? publisher, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        if (kind.Stream != stream.Name)
        {
            throw new ArgumentException($"'{kind.Name}' is not given the events of '{stream.Name}', so it would never catch up.", nameof(kind));
        }

        // Until then it knows of no other, and would say that none serves the kind.
        return _link.IsStarted
            ? _feeds.CatchUpAsync(kind.Name, stream.Name, publisher, timeout ?? _link.Options.ReplyTimeout, cancellationToken)
            : throw new InvalidOperationException($"'{Name}' has not started, so it cannot tell how far '{kind.Name}' is; await {nameof(StartAsync)} first.");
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

    private void Add<TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, IActor<TMessage>> factory, SpawnOptions? options)
    {
        if (_started)
        {
            throw new InvalidOperationException($"'{Name}' has started, so '{kind.Name}' would have refused messages already; serve it first.");
        }

        _kinds.Add(kind.Name, new ServedKind<TMessage>(kind, Make, options ?? SpawnOptions.Default, _runtime));

        IActor<TMessage> Make(string key) => kind.DecodeKey(key) switch
        {
            DecodeOutcome<TKey>.Decoded decoded => factory(decoded.Message),
            DecodeOutcome<TKey>.Malformed malformed => throw new FormatException(malformed.Reason),
        };
    }
}
