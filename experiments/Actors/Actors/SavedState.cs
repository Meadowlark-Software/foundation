using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>One actor's state as last saved, and the durable commands it has handled.</summary>
/// <remarks>
/// Handling a message and saving what it did are two steps, so that one save can do for several messages. Until it is done,
/// whatever they would have others know is held. For an actor that keeps no state, it runs the handlers and does nothing else.
/// </remarks>
internal sealed class SavedState
{
    /// <summary>The property that holds what the actor itself keeps.</summary>
    public const string State = "state";

    private readonly HandledCommands _commands = new();
    private readonly List<HeldReplies> _held = [];
    private readonly ActorPath _actor;
    private readonly ActorRuntime _runtime;
    private readonly IActorStore? _store;
    private readonly WorkMark _mark;
    private readonly bool _isKept;

    // Whether the actor handles the reply to a kind's request, while it handles a message.
    private Func<string, string, bool>? _wantsReply;

    // What an actor never saved starts from.
    private byte[]? _initial;

    // Null while what the store holds is unknown: before the first load, and after a save that failed.
    private (byte[] Json, ulong Revision)? _saved;

    // What the last message left, or null once it is saved.
    private HandledState? _handled;

    public SavedState(object actor, ActorPath path, ActorRuntime runtime)
    {
        _isKept = actor is IStateful;
        if (_isKept && runtime.Store is null)
        {
            throw new InvalidOperationException($"'{path}' keeps its state, so its system or node must be given an {nameof(IActorStore)}.");
        }

        if (actor is IPublisher && runtime.Node is not { CanPublish: true })
        {
            throw new InvalidOperationException($"'{path}' publishes events, so it must be served by a node that is given an {nameof(IEventLog)}.");
        }

        _actor = path;
        _runtime = runtime;
        _store = _isKept ? runtime.Store : null;
        _mark = new WorkMark(path, _isKept ? runtime.Node?.Marks : null);
    }

    /// <summary>Gets a value indicating whether the actor's state is kept, but what is in the store is not known.</summary>
    public bool IsUnknown => _isKept && _saved is null;

    /// <summary>Gets a value indicating whether messages were handled that no save was made for yet.</summary>
    public bool IsUnsaved => _held.Count > 0;

    /// <summary>Gets how often what is saved was found or made to be other than before.</summary>
    public long Changes { get; private set; }

    /// <summary>Gets a value indicating whether the last handler had to wait for something.</summary>
    public bool DidWait { get; private set; }

    /// <summary>Gets the replies that the message being handled leaves for later.</summary>
    public OwedReplies Owed { get; } = new();

    /// <summary>Gets what the actor has still to do. A handler changes it as it does the state.</summary>
    public SavedWork Work { get; } = new();

    public bool HasHandled(CommandId? command) => command is not null && _commands.Contains(command);

    /// <returns>The reply to a command handled, if its sender wants one.</returns>
    public byte[]? ReplyTo(CommandId command) => _commands.ReplyTo(command);

    /// <summary>Notes that a command is as good as handled, though its handler failed.</summary>
    public void SkipCommand(CommandId command) => _commands.Add(command);

    /// <summary>Notes that a sender will not give a command again. That goes with a later save, as it is not worth one.</summary>
    public void FinishCommand(CommandId command, TimeSpan wait) => _commands.Finish(command, _runtime.Time.GetUtcNow() + Delivery.Extra(wait));

    /// <summary>Gives an actor the state its last handled message left, loading it if that is not known.</summary>
    public async Task RestoreAsync(object actor)
    {
        if (actor is not IStateful stateful || _store is null)
        {
            return;
        }

        _initial ??= Write(stateful, Work.Outbox);
        if (_saved is null)
        {
            var stored = await _store.LoadAsync(_actor).ConfigureAwait(false);
            _saved = (stored?.Json ?? _initial, stored?.Revision ?? 0);
            Changes++;
        }

        Read(stateful, _handled?.Json ?? _saved.Value.Json);
        if (_handled is null)
        {
            if (Work.IsAny)
            {
                await _mark.SetAsync().ConfigureAwait(false);
            }

            Dispatch(Take(_saved.Value.Json, isLast: false));
        }
    }

    /// <summary>Forgets what the store holds, so that it is read again. Nothing may be unsaved.</summary>
    public void Forget() => _saved = null;

    /// <summary>Takes over a mark an earlier run left, so that this one removes it when it stops with nothing to finish.</summary>
    public Task TakeMarkAsync() => _mark.SetAsync();

    /// <summary>Adds a message to those saved, and then sent, when the handler running now is done.</summary>
    public void Send<TOther>((ActorKind<TOther> Kind, string Key) receiver, TOther message)
    {
        CheckCanSend();
        Work.Outbox.Add(_actor, receiver, message, _wantsReply!, _runtime.Time); // Not null, as was just checked.
    }

    /// <summary>Adds an event to those saved, and then published, when the handler running now is done.</summary>
    public void Publish(UnsentMessage published)
    {
        CheckCanSend();
        if (_runtime.Node is not { CanPublish: true })
        {
            throw new InvalidOperationException($"'{_actor}' cannot publish, as its node was given no {nameof(IEventLog)}.");
        }

        Work.Outbox.Add(_actor, published, _runtime.Time);
    }

    /// <exception cref="InvalidOperationException">What the actor sends now would not be saved.</exception>
    public void CheckCanSend()
    {
        if (!_isKept || _runtime.Node is null || _actor.Parent is not { Parent: null })
        {
            throw new InvalidOperationException(
                $"'{_actor}' cannot send a message that must arrive, or be reminded, as that must be saved first; only an {nameof(IStateful)} actor served by a node can.");
        }

        if (_wantsReply is null)
        {
            throw new InvalidOperationException($"'{_actor}' is not handling a message, so there is no save for this to go with.");
        }
    }

    /// <summary>Runs a handler. What it did is saved, and the replies and messages it made are sent, by <see cref="CommitAsync"/>.</summary>
    /// <param name="actor">The actor, already restored.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="delivery">How the message it handles was delivered, if it is to be confirmed.</param>
    /// <param name="wantsReply">Tells whether the actor handles the reply to a request it sends, by its kind and name.</param>
    /// <param name="isLast">Whether the actor then stops.</param>
    public async Task HandleAsync(object actor, Func<ValueTask> handler, Delivery? delivery, Func<string, string, bool> wantsReply, bool isLast = false)
    {
        DidWait = false;
        if (actor is not IStateful stateful || _store is null)
        {
            // An actor started by another's handler would otherwise have its replies held by that one.
            HeldReplies.Hold(null);
            await handler().ConfigureAwait(false);
            return;
        }

        if (_saved is null)
        {
            throw new InvalidOperationException($"'{_actor}' was not restored before it was given a message.");
        }

        var replies = new HeldReplies();
        HeldReplies.Hold(replies);
        _wantsReply = wantsReply;
        Owed.Clear();
        try
        {
            await RunAsync(handler).ConfigureAwait(false);
            Owed.CheckHeldBy(stateful, _actor);
            if (delivery?.Command is { } command)
            {
                _commands.Add(command, delivery.Reply);
            }

            // Only then, so that a question, which changes nothing, is not a save.
            if (delivery?.Command is not null || isLast)
            {
                _commands.Tidy(_runtime.Time.GetUtcNow());
            }

            // Then nothing is left of the actor, and its state is deleted.
            if (isLast && Work.Outbox.IsEmpty && Write(stateful, new Outbox()).AsSpan().SequenceEqual(_initial))
            {
                Work.Outbox.StartOver();
            }

            _handled = Take(Write(stateful, Work.Outbox), isLast);
            _held.Add(replies);
        }
        catch
        {
            replies.Drop();
            throw;
        }
        finally
        {
            _wantsReply = null;
        }
    }

    /// <summary>Has something done once the message just handled is saved.</summary>
    /// <param name="saved">What is done.</param>
    /// <param name="failed">What is done instead if it cannot be.</param>
    public void WhenSaved(Action saved, Action failed)
    {
        if (_held is [.., var last])
        {
            last.Add(saved, failed);
        }
        else
        {
            saved();
        }
    }

    /// <summary>Saves the state if it changed, then sends what the messages handled since the last save have others know.</summary>
    /// <remarks>If it throws, all of them have failed, and the actor must be restored.</remarks>
    public async Task CommitAsync()
    {
        if (_store is null)
        {
            return;
        }

        // What this has others do is no part of a handler that may be running.
        HeldReplies.Hold(null);
        if (_handled is { } handled)
        {
            try
            {
                await SaveAsync(handled, _store).ConfigureAwait(false);
            }
            catch
            {
                Abandon();
                throw;
            }

            _handled = null;
            Dispatch(handled);
        }

        HeldReplies[] held = [.. _held];
        _held.Clear();
        foreach (var replies in held)
        {
            replies.Release();
        }
    }

    /// <summary>Undoes all that was handled and not saved. The actor must then be restored.</summary>
    public void Abandon()
    {
        _handled = null;
        HeldReplies[] held = [.. _held];
        _held.Clear();
        foreach (var replies in held)
        {
            replies.Drop();
        }
    }

    // A handler that waits for something does not keep those before it waiting too.
    private async Task RunAsync(Func<ValueTask> handler)
    {
        var running = handler().AsTask();
        DidWait = !running.IsCompleted;
        if (DidWait && IsUnsaved)
        {
            try
            {
                await CommitAsync().ConfigureAwait(false);
            }
            catch
            {
                // It started from what is now undone, so what becomes of it does not matter, but two may not run at once.
                await running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                throw;
            }
        }

        await running.ConfigureAwait(false);
    }

    private async Task SaveAsync(HandledState handled, IActorStore store)
    {
        if (_saved is not { } saved)
        {
            throw new InvalidOperationException($"'{_actor}' was not restored before it was saved.");
        }

        if (!handled.Json.AsSpan().SequenceEqual(saved.Json))
        {
            if (handled.HasWork)
            {
                await _mark.SetAsync().ConfigureAwait(false);
            }

            _saved = null;

            // One that is as if it never handled anything is not worth keeping.
            var revision = handled.Json.AsSpan().SequenceEqual(_initial)
                ? await store.DeleteAsync(_actor, saved.Revision).ConfigureAwait(false)
                : await store.SaveAsync(_actor, handled.Json, saved.Revision).ConfigureAwait(false);
            _saved = (handled.Json, revision ?? throw new ActorStateConflictException(
                $"'{_actor}' was changed elsewhere since revision {saved.Revision}, so another copy of it is running."));
            Changes++;
        }

        _commands.DropNotices();
        if (handled is { IsLast: true, HasWork: false })
        {
            await _mark.ClearAsync().ConfigureAwait(false);
        }
    }

    private void Dispatch(HandledState handled)
    {
        if (handled.Unsent is { Source: { } source, Messages: { Count: > 0 } messages })
        {
            _runtime.Node?.Sends.Add(_actor, source, messages);
        }

        _runtime.Node?.Reminders.Set(_actor, handled.Reminders);
        if (handled.HasWork)
        {
            _runtime.Node?.Sends.HandOverIfMoved(_actor);
        }
    }

    private HandledState Take(byte[] json, bool isLast) => new(Json: json, Unsent: Work.Outbox.Take(), Reminders: Work.Reminders.All, HasWork: Work.IsAny, IsLast: isLast);

    private byte[] Write(IStateful actor, Outbox outbox) => WireFrame.Write(json =>
    {
        json.WritePropertyName(State);
        actor.WriteState(new WireWriter(json));
        _commands.Write(json);
        outbox.Write(json);
        Work.SetAside.Write(json);
        Work.Reminders.Write(json);
    });

    private void Read(IStateful actor, byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        actor.ReadState(new WireReader(document.RootElement.GetProperty(State)));
        _commands.Read(document.RootElement);
        Work.Read(document.RootElement);
    }
}
