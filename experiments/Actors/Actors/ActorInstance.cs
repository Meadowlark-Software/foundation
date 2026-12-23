namespace Meadowlark.Foundation.Actors;

/// <summary>The actor object a cell runs now, together with its saved state, and what running each kind of envelope does to both.</summary>
internal sealed class ActorInstance<TMessage>
{
    private readonly Func<IActor<TMessage>> _factory;
    private readonly ActorKind<TMessage>? _kind;
    private readonly ActorRuntime _runtime;
    private readonly int? _setAsideAfter;
    private IActor<TMessage> _actor;

    /// <param name="path">The actor's path.</param>
    /// <param name="factory">Makes the actor.</param>
    /// <param name="kind">Its kind, if it is found by key.</param>
    /// <param name="runtime">What it shares with others.</param>
    /// <param name="setAsideAfter">As <see cref="SpawnOptions.SetAsideAfter"/>.</param>
    public ActorInstance(ActorPath path, Func<IActor<TMessage>> factory, ActorKind<TMessage>? kind, ActorRuntime runtime, int? setAsideAfter)
    {
        Path = path;
        _factory = factory;
        _kind = kind;
        _runtime = runtime;
        _setAsideAfter = setAsideAfter;
        _actor = factory();
        State = new SavedState(_actor, path, runtime);
        Askers = new KeptAskers<TMessage>(path, kind, runtime, State);
    }

    public ActorPath Path { get; }

    public SavedState State { get; }

    public KeptAskers<TMessage> Askers { get; }

    public bool IsStateful => _actor is IStateful;

    public Task RestoreAsync() => State.RestoreAsync(_actor);

    /// <summary>Makes the actor anew, with the state last saved.</summary>
    public async Task ReplaceAsync()
    {
        _actor = _factory();
        await RestoreAsync().ConfigureAwait(false);
    }

    /// <summary>Has the actor handle a message, unless it is a durable command it has handled.</summary>
    /// <returns>Whether it is handled, which it is not when it comes too late to tell.</returns>
    public async Task<bool> ReceiveAsync(Envelope<TMessage>.Message told, CellContext<TMessage> context)
    {
        var delivery = told.Delivery;
        if (delivery?.Command is { } command && State.HasHandled(command))
        {
            // A handler that did not reply kept who asked, so the reply comes later, or already has.
            delivery.Reply = State.ReplyTo(command);
            delivery.IsReplyKept = delivery is { Wanted: not null, Reply: null };
            return true;
        }

        if (delivery?.IsStale(_runtime.Time.GetUtcNow()) is true)
        {
            return false;
        }

        context.Begin(delivery?.Wanted?.KeepWith(delivery) ?? told.ReplyTo, delivery?.Command);
        await State.HandleAsync(_actor, ReceiveAsync, delivery, WantsReply).ConfigureAwait(false);
        return true;

        async ValueTask ReceiveAsync()
        {
            await _actor.Receive(told.Value, context).ConfigureAwait(false);
            if (delivery is { Wanted: not null, Reply: null, IsReplyKept: false })
            {
                throw new InvalidOperationException($"'{Path}' was sent a request, but its handler returned without replying. What replies later must be kept in the state, with the context's {nameof(IActorContext<>.Keep)}.");
            }
        }
    }

    /// <param name="signal">The signal.</param>
    /// <param name="context">The actor's context.</param>
    /// <param name="save">Whether to save, which would overwrite a state that was never loaded.</param>
    public async Task SignalAsync(Signal signal, CellContext<TMessage> context, bool save = true)
    {
        context.Begin(null, null);
        ValueTask Handle() => _actor.OnSignal(signal, context);
        await (save ? State.HandleAsync(_actor, Handle, null, WantsReply, isLast: signal is Signal.Stopping) : Handle().AsTask()).ConfigureAwait(false);
    }

    /// <summary>Has the actor forget a message it sent, now handled, once it has handled the reply if it wants one, and save both.</summary>
    /// <returns>Whether there was a reply to handle.</returns>
    public async Task<bool> ForgetSentAsync(CommandId command, SentAnswer answer, CellContext<TMessage> context)
    {
        var reply = answer.Reply;
        // It is not there when the save was done, but its answer was lost. The actor may also have stopped wanting it.
        if (State.FindUnsent(command) is not { WantsReply: true } sent
            || _actor is not IReplyHandler<TMessage> handler
            || (reply is not null && new SentReply(sent, reply) is var known && !handler.HandlesReplyTo(known.Kind, known.Request)))
        {
            await State.ForgetSentAsync(_actor, command).ConfigureAwait(false);
            return false;
        }

        if (answer.IsLater)
        {
            await State.AwaitReplyAsync(_actor, sent).ConfigureAwait(false);
            return false;
        }

        if (reply is null)
        {
            throw new InvalidOperationException($"'{Path}' wants a reply to what it sent to '{sent.Kind}/{sent.Key}', which gave none.");
        }

        context.Begin(null, null);
        await State.HandleReplyAsync(_actor, () => handler.ReceiveReply(new SentReply(sent, reply), context), command, WantsReply).ConfigureAwait(false);
        return true;
    }

    /// <summary>Has the actor handle the reply to a request that was handled before, unless it has, as the request is then forgotten.</summary>
    public async Task ReceiveLateReplyAsync(Envelope<TMessage>.LateReply late, CellContext<TMessage> context)
    {
        if (State.FindUnsent(late.Request) is not { } sent)
        {
            return;
        }

        var reply = new SentReply(sent, late.Reply);
        context.Begin(null, null);
        await State.HandleReplyAsync(
            _actor,
            () => _actor is IReplyHandler<TMessage> handler && handler.HandlesReplyTo(reply.Kind, reply.Request) ? handler.ReceiveReply(reply, context) : default,
            late.Request,
            WantsReply).ConfigureAwait(false);
    }

    /// <summary>
    /// Saves a message the actor failed to handle often enough beside its state, so that its sender goes on to the next.
    /// </summary>
    /// <returns>Whether it is saved.</returns>
    public async Task<bool> TrySetAsideAsync(Delivery? delivery, Exception error)
    {
        if (delivery is not { Command: { } command, Json: { } json } || !IsStateful || delivery.Wanted is not null || !(delivery.Failures + 1 >= _setAsideAfter))
        {
            return false;
        }

        try
        {
            await RestoreAsync().ConfigureAwait(false);
            // Before the save, whose answer may be lost: rather told twice than never.
            _runtime.Failed?.Invoke(Path, new MessageStuckException(
                $"'{Path}' failed {delivery.Failures + 1} times to handle message {command.Number} of '{command.Source}', and sets it aside until it next starts.", error));
            await State.SetAsideAsync(_actor, new SetAsideMessage(command, json)).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Then the message is not set aside, and comes again.
        catch (Exception)
#pragma warning restore CA1031
        {
            return false;
        }

        return true;
    }

    /// <summary>Has the actor handle what it set aside, as it may be able to by now. What still fails stays.</summary>
    /// <param name="context">The actor's context.</param>
    /// <param name="only">The one to handle, or <see langword="null"/> for all.</param>
    /// <returns>Whether any was handled.</returns>
    public async Task<bool> RetrySetAsideAsync(CellContext<TMessage> context, CommandId? only = null)
    {
        var isAnyHandled = false;
        foreach (var message in State.SetAside.Where(message => only is null || message.Command == only))
        {
            try
            {
                var again = _kind?.Decode(message.Json) switch
                {
                    DecodeOutcome<TMessage>.Decoded decoded => decoded.Message,
                    DecodeOutcome<TMessage>.Malformed malformed => throw new FormatException(malformed.Reason),
                    _ => throw new InvalidOperationException($"'{Path}' has no kind to read a message with."),
                };
                context.Begin(null, message.Command);
                await State.HandleSetAsideAsync(_actor, () => _actor.Receive(again, context), message, WantsReply).ConfigureAwait(false);
                isAnyHandled = true;
            }
#pragma warning disable CA1031 // Whatever is wrong with it, it is kept, and the actor goes on without it.
            catch (Exception error)
#pragma warning restore CA1031
            {
                _runtime.Failed?.Invoke(Path, new MessageStuckException(
                    $"'{Path}' still fails to handle message {message.Command.Number} of '{message.Command.Source}', which it set aside.", error));
                await ReplaceAsync().ConfigureAwait(false);
            }
        }

        return isAnyHandled;
    }

    /// <returns>Whether the message was set aside, and is not any more.</returns>
    public async Task<bool> DropSetAsideAsync(CommandId command)
    {
        if (State.SetAside.FirstOrDefault(message => message.Command == command) is not { } found)
        {
            return false;
        }

        await State.HandleSetAsideAsync(_actor, () => default, found, WantsReply).ConfigureAwait(false);
        return true;
    }

    private bool WantsReply(string kind, string request) => _actor is IReplyHandler<TMessage> handler && handler.HandlesReplyTo(kind, request);
}
