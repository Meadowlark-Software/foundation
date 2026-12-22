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
        _runtime = new ActorRuntime(Time: time, Store: store, Sends: _sends, Failed: options.ActorFailed);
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
        // Two nodes of one name would each run the same actors. This catches a slip, not two that start at once.
        if (await _link.RequestAsync(Name, WireFrame.Write(json => json.WriteBoolean(WireFrame.Ping, true)), cancellationToken).ConfigureAwait(false) is not null)
        {
            throw new InvalidOperationException($"A node named '{Name}' is already running.");
        }

        _started = true;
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
    public async ValueTask DisposeAsync()
    {
        await _sends.DisposeAsync().ConfigureAwait(false);
        if (_listening is not null)
        {
            await _listening.DisposeAsync().ConfigureAwait(false);
        }

        await Task.WhenAll(_served.Values.Select(served => served.StopAsync())).ConfigureAwait(false);
        _link.Dispose();
    }

    async Task<(string? Reason, byte[]? Reply)> INodeActors.DeliverAsync(UnsentMessage message, CommandId command, int failures, CancellationToken cancellationToken)
    {
        var sending = new Sending(WireConfirm.Handled, _link.Options.ReplyTimeout) { Command = command, Failures = failures, WantsReply = message.WantsReply };
        var frame = WireFrame.WriteMessage((message.Kind, message.Key), sending, json => json.WriteRawValue(message.Json));
        var owner = _placement.OwnerOf(message.Kind, message.Key);

        // The owner answers within the wait it was given, so twice that means it is gone.
        using var limit = new CancellationTokenSource(sending.Wait * 2, _link.Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        var answer = owner == Name
            ? await ReceiveAsync(frame).AsTask().WaitAsync(wait.Token).ConfigureAwait(false)
            : await _link.RequestAsync(owner, frame, wait.Token).ConfigureAwait(false);
        if (answer is null)
        {
            return (nameof(TellOutcome.Unreachable), null);
        }

        var outcome = WireFrame.ReadAnswer(answer).Answer;
        return outcome == WireAnswer.Handled ? (null, WireFrame.ReadReply(answer)) : (outcome.ToString(), null);
    }

    async Task<string?> INodeActors.ForgetAsync(ActorPath sender, CommandId command, byte[]? reply) =>
        await ServedOf(sender).ForgetSentAsync(sender.Name, command, reply).ConfigureAwait(false) ? null : "NotSaved";

    void INodeActors.ReportStuck(string kind, string key, string problem) =>
        _runtime.Failed?.Invoke(ActorPath.TopLevel(kind).Child(key), new MessageStuckException(problem));

    void INodeActors.Finish(string kind, string key, CommandId command)
    {
        var frame = WireFrame.WriteFinished((kind, key), command);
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
            && await store.LoadAsync(actor).ConfigureAwait(false) is { } saved
            && SavedState.HasUnfinished(saved.Json))
        {
            ServedOf(actor).Start(actor.Name);
        }

        return null;
    }

    async Task<string?> INodeActors.StartAllUnsentAsync(CancellationToken cancellationToken)
    {
        foreach (var kind in _served.Keys)
        {
            // Not null, as a node with no store does not ask for this.
            await foreach (var key in _runtime.Store!.ListKeysAsync(kind, cancellationToken).ConfigureAwait(false))
            {
                if (_placement.OwnerOf(kind, key) == Name)
                {
                    var actor = ActorPath.TopLevel(kind).Child(key);
                    try
                    {
                        await ((INodeActors)this).StartIfUnsentAsync(actor).ConfigureAwait(false);
                    }
                    catch (FormatException error)
                    {
                        // Its kind had keys of another type when it was saved. Trying again would only hold up the others.
                        _runtime.Failed?.Invoke(actor, error);
                    }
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
        if (frame.Json.TryGetProperty(WireFrame.Finished, out var finished))
        {
            served.FinishCommand(key, WireFrame.ReadCommand(finished));
            return WireFrame.WriteAnswer(WireAnswer.Accepted);
        }

        var sending = new Sending(
            frame.Field(WireFrame.Confirm, WireValues.Enum<WireConfirm>()),
            TimeSpan.FromMilliseconds(frame.Field(WireFrame.Wait, WireValues.OfInt64)))
        {
            Command = frame.Json.TryGetProperty(WireFrame.Source, out _) ? WireFrame.ReadCommand(frame.Json) : null,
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
