using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>A node that places actors by hashing or any other fixed rule, and reaches the others over a transport.</summary>
public sealed class ActorNode : IActorNode, INodeActors
{
    private readonly Dictionary<string, IServedKind> _served = new(StringComparer.Ordinal);
    private readonly IActorPlacement _placement;
    private readonly IActorTransport _transport;
    private readonly NodeLink _link;
    private readonly NodeReplies _replies;
    private readonly ActorRuntime _runtime;
    private readonly NodeSends _sends;
    private readonly NodeName _name;
    private readonly Lazy<Task> _stopped;
    private IAsyncDisposable? _listening;
    private bool _started;

    /// <summary>Initializes a new instance of the <see cref="ActorNode"/> class.</summary>
    /// <param name="options">The node's name and defaults.</param>
    /// <param name="placement">Which node owns each actor, the same on every node.</param>
    /// <param name="transport">The way to the other nodes.</param>
    /// <param name="time">The clock actors read and waits are measured on.</param>
    /// <param name="store">Where actors that keep their state keep it, shared by every node.</param>
    public ActorNode(
        ActorNodeOptions options, IActorPlacement placement, IActorTransport transport, TimeProvider time, IActorStore? store = null)
    {
        if (options.Name.Length == 0 || !options.Name.All(each => char.IsAsciiLetterOrDigit(each) || each == '-'))
        {
            throw new ArgumentException($"Expected a node name of letters, digits and hyphens, but was given '{options.Name}'.", nameof(options));
        }

        _placement = placement;
        _transport = transport;
        _link = new NodeLink(options, transport, time);
        _replies = new NodeReplies(_link);
        _sends = new NodeSends(_link, this);
        _name = new NodeName(_link, store);
        _stopped = new Lazy<Task>(StopAsync);
        _runtime = new ActorRuntime(Time: time, Store: store, Sends: _sends, Replies: _replies, Failed: options.ActorFailed);
    }

    private string Name => _link.Options.Name;

    /// <inheritdoc/>
    public void Serve<TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, IActor<TMessage>> factory, SpawnOptions? options = null)
    {
        if (_started)
        {
            throw new InvalidOperationException($"'{Name}' has started, so '{kind.Name}' would have refused messages already; serve it first.");
        }

        _served.Add(kind.Name, new ServedKind<TMessage>(kind, Make, options ?? SpawnOptions.Default, _runtime));

        IActor<TMessage> Make(string key) => kind.DecodeKey(key) switch
        {
            DecodeOutcome<TKey>.Decoded decoded => factory(decoded.Message),
            DecodeOutcome<TKey>.Malformed malformed => throw new FormatException(malformed.Reason),
        };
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

        _started = true;
        await _name.ClaimAsync(Replaced).ConfigureAwait(false);
        _listening = await _transport.ListenAsync(Name, ReceiveAsync, cancellationToken).ConfigureAwait(false);
        if (_runtime.Store is not null)
        {
            _sends.RecoverAll();
        }
    }

    /// <inheritdoc/>
    public IActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key)
    {
        var name = kind.EncodeKey(key);
        var path = ActorPath.TopLevel(kind.Name).Child(name);
        var owner = _placement.OwnerOf(kind.Name, name);
        if (owner != Name)
        {
            return new RemoteActorRef<TMessage>(kind, path, owner, _link, _replies);
        }

        return _served.TryGetValue(kind.Name, out var served)
            ? ((ServedKind<TMessage>)served).Get(name)
            : throw new InvalidOperationException($"'{path}' is placed on this node, '{Name}', which does not serve '{kind.Name}'.");
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => new(_stopped.Value);

    private async Task<bool> IsRunningAsync(CancellationToken cancellationToken)
    {
        var ping = WireFrame.Write(json => json.WriteBoolean(WireFrame.Ping, true));

        // Without a store there is no claim, so only an answer will do.
        using var limit = new CancellationTokenSource(_runtime.Store is null ? Timeout.InfiniteTimeSpan : _link.Options.ReplyTimeout, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            return await _link.RequestAsync(Name, ping, wait.Token).ConfigureAwait(false) is not null;
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return false;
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
        await _sends.DisposeAsync().ConfigureAwait(false);
        if (_listening is not null)
        {
            await _listening.DisposeAsync().ConfigureAwait(false);
        }

        await Task.WhenAll(_served.Values.Select(served => served.StopAsync())).ConfigureAwait(false);
        await _name.DisposeAsync().ConfigureAwait(false);
        _link.Dispose();
    }

    async Task<(string? Reason, SentAnswer Answer)> INodeActors.DeliverAsync(UnsentMessage message, CommandId command, int failures, CancellationToken cancellationToken)
    {
        // Noted before the name is checked, so that whatever holds this up after counts as its age.
        var sentAt = _link.Time.GetUtcNow();
        if (!await _name.IsHeldAsync().ConfigureAwait(false))
        {
            return (nameof(Replaced), SentAnswer.None);
        }

        var sending = new Sending(WireConfirm.Handled, _link.Options.ReplyTimeout) { Command = command, SentAt = sentAt, Trace = message.Trace, Failures = failures, WantsReply = message.WantsReply, RepliesTo = message.RepliesTo };
        var isToAsk = message.Kind == UnsentMessage.ToAsk;
        var frame = isToAsk
            ? WireFrame.WriteReply(message.Key, message.Json)
            : WireFrame.WriteMessage((message.Kind, message.Key), sending, json => json.WriteRawValue(message.Json));
        var owner = isToAsk ? message.Key.Split('/')[0] : _placement.OwnerOf(message.Kind, message.Key);

        // The owner answers within the wait it was given, so twice that means it is gone.
        using var limit = new CancellationTokenSource(sending.Wait * 2, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var answer = owner == Name
            ? await ReceiveAsync(frame).AsTask().WaitAsync(wait.Token).ConfigureAwait(false)
            : await _link.RequestAsync(owner, frame, wait.Token).ConfigureAwait(false);
        if (isToAsk)
        {
            // An ask ends with its node, so when that is gone nobody waits.
            return (null, SentAnswer.None);
        }

        if (answer is null)
        {
            return (nameof(TellOutcome.Unreachable), SentAnswer.None);
        }

        var outcome = WireFrame.ReadAnswer(answer).Answer;
        return outcome == WireAnswer.Handled ? (null, WireFrame.ReadHandled(answer)) : (outcome.ToString(), SentAnswer.None);
    }

    async Task<string?> INodeActors.ForgetAsync(ActorPath sender, CommandId command, SentAnswer answer) =>
        await ServedOf(sender).ForgetSentAsync(sender.Name, command, answer).ConfigureAwait(false) ? null : "NotSaved";

    /// <summary>Gives the messages that a kind's actors, on any node, have set aside.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind, which this node need not serve.</param>
    /// <returns>The messages, to list, and to try again or drop.</returns>
    public SetAsideReview<TMessage, TKey> SetAside<TMessage, TKey>(ActorKind<TMessage, TKey> kind) => new(
        kind, _runtime.Store ?? throw new InvalidOperationException($"'{Name}' was given no {nameof(IActorStore)}, so its actors set nothing aside."), this);

    async Task<bool> INodeActors.SettleSetAsideAsync((string Kind, string Key) actor, CommandId command, bool isRetry, CancellationToken cancellationToken)
    {
        var frame = WireFrame.WriteSetAside(actor, command, isRetry);
        var owner = _placement.OwnerOf(actor.Kind, actor.Key);
        var answer = owner == Name ? await ReceiveAsync(frame).ConfigureAwait(false) : await _link.RequestAsync(owner, frame, cancellationToken).ConfigureAwait(false);
        return answer is not null && WireFrame.ReadAnswer(answer).Answer == WireAnswer.Handled;
    }

    void INodeActors.ReportStuck(string kind, string key, string problem) =>
        _runtime.Failed?.Invoke(ActorPath.TopLevel(kind).Child(key), new MessageStuckException(problem));

    void INodeActors.Finish(string kind, string key, CommandId command)
    {
        if (kind == UnsentMessage.ToAsk)
        {
            return;
        }

        var frame = WireFrame.WriteFinished((kind, key), command, _link.Options.ReplyTimeout);
        var owner = _placement.OwnerOf(kind, key);
        if (owner == Name)
        {
            _ = ReceiveAsync(frame).AsTask();
        }
        else
        {
            _link.Send(owner, frame);
        }
    }

    async Task<string?> INodeActors.StartIfUnsentAsync(ActorPath actor)
    {
        if (_runtime.Store is { } store
            && await store.LoadAsync(actor).ConfigureAwait(false) is { Json: { } saved }
            && SavedState.HasUnfinished(saved))
        {
            ServedOf(actor).Start(actor.Name);
        }

        return null;
    }

    async Task<string?> INodeActors.StartAllUnsentAsync(CancellationToken cancellationToken)
    {
        foreach (var (kind, served) in _served)
        {
            // Not null, as a node with no store does not ask for this.
            await foreach (var key in _runtime.Store!.ListMarkedAsync(kind, cancellationToken).ConfigureAwait(false))
            {
                if (_placement.OwnerOf(kind, key) != Name)
                {
                    continue;
                }

                try
                {
                    served.StartMarked(key);
                }
                catch (FormatException error)
                {
                    // Its kind had keys of another type when it was saved. Trying again would only hold up the others.
                    _runtime.Failed?.Invoke(ActorPath.TopLevel(kind).Child(key), error);
                }
            }
        }

        return null;
    }

    // Only an actor this node serves can have sent anything, and its path is its kind and key.
    private IServedKind ServedOf(ActorPath actor) => _served[actor.Parent!.Name];

    private async ValueTask<byte[]> ReceiveAsync(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes, WireFrame.Strict);
            var frame = document.RootElement;
            if (frame.TryGetProperty(WireFrame.Ping, out _))
            {
                return WireFrame.WriteAnswer(WireAnswer.Accepted);
            }

            var reader = new WireReader(frame);
            if (frame.TryGetProperty(WireFrame.Reply, out _))
            {
                _replies.Complete(reader.Field(WireFrame.Reply, WireValues.OfString), reader);
                return WireFrame.WriteAnswer(WireAnswer.Accepted);
            }

            return await ReceiveMessageAsync(reader).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Whatever is wrong with another process's message is told to it, and this node runs on.
        catch (Exception error)
#pragma warning restore CA1031
        {
            _link.CountDropped("refused");
            return WireFrame.WriteAnswer(WireAnswer.Refused, error.Message);
        }
    }

    private async ValueTask<byte[]> ReceiveMessageAsync(WireReader frame)
    {
        var kind = frame.Field(WireFrame.Kind, WireValues.OfString);
        var key = frame.Field(WireFrame.Key, WireValues.OfString);
        var served = ServedHere(kind, key);
        if (!await _name.MayReceiveAsync().ConfigureAwait(false))
        {
            throw new InvalidOperationException($"This process was '{Name}', but another has taken its place.");
        }

        if (frame.Json.TryGetProperty(WireFrame.Finished, out var finished))
        {
            served.FinishCommand(key, WireFrame.ReadCommand(finished), TimeSpan.FromMilliseconds(finished.GetProperty(WireFrame.Wait).GetInt64()));
            return WireFrame.WriteAnswer(WireAnswer.Accepted);
        }

        if (frame.Json.TryGetProperty(WireFrame.SetAside, out var setAside))
        {
            var isRid = await served.SettleSetAsideAsync(key, WireFrame.ReadCommand(setAside), setAside.GetProperty(WireFrame.Retry).GetBoolean()).ConfigureAwait(false);
            return WireFrame.WriteAnswer(isRid ? WireAnswer.Handled : WireAnswer.Failed);
        }

        using var span = ActorTracing.Receive(
            ActorPath.TopLevel(kind).Child(key), frame.Json.TryGetProperty(WireFrame.Trace, out var trace) ? trace.GetString() : null);
        var sending = new Sending(
            frame.Field(WireFrame.Confirm, WireValues.Enum<WireConfirm>()),
            TimeSpan.FromMilliseconds(frame.Field(WireFrame.Wait, WireValues.OfInt64)))
        {
            Command = frame.Json.TryGetProperty(WireFrame.Source, out _) ? WireFrame.ReadCommand(frame.Json) : null,
            SentAt = frame.Json.TryGetProperty(WireFrame.SentAt, out var sentAt) ? DateTimeOffset.FromUnixTimeMilliseconds(sentAt.GetInt64()) : null,
            RepliesTo = frame.Json.TryGetProperty(WireFrame.RepliesTo, out var repliesTo) ? WireFrame.ReadCommand(repliesTo) : null,
            WantsReply = frame.Json.TryGetProperty(WireFrame.WantsReply, out var wants) && wants.GetBoolean(),
            Failures = frame.Json.TryGetProperty(WireFrame.Failures, out var failures) ? failures.GetInt32() : 0,
            ReplyTo = frame.Json.TryGetProperty(WireFrame.ReplyTo, out var replyTo) ? WireValues.OfString.Read(new WireReader(replyTo)) : null,
        };

        var answer = await served.ReceiveAsync(key, frame.Json.GetProperty(WireFrame.Message), sending, _replies).ConfigureAwait(false);
        if (sending.Confirm == WireConfirm.None && WireFrame.ReadAnswer(answer).Answer is var outcome and not WireAnswer.Accepted)
        {
            _link.CountDropped(outcome.ToString());
        }

        return answer;
    }

    private IServedKind ServedHere(string kind, string key)
    {
        // A sender with another placement would otherwise start a second copy of an actor here.
        var owner = _placement.OwnerOf(kind, key);
        if (owner != Name)
        {
            throw new InvalidOperationException($"'{Name}' was sent a message for '{kind}/{key}', which its placement puts on '{owner}'.");
        }

        return _served.TryGetValue(kind, out var served)
            ? served
            : throw new InvalidOperationException($"'{Name}' serves [{string.Join(", ", _served.Keys)}], not '{kind}'.");
    }
}
