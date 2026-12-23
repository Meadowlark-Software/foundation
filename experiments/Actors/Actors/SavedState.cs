using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>One actor's state as last saved, and the durable commands it has handled.</summary>
/// <remarks>For an actor that keeps no state, it runs the handlers and does nothing else.</remarks>
internal sealed class SavedState
{
    private const string State = "state";

    private readonly HandledCommands _commands = new();
    private readonly ActorPath _actor;
    private readonly ActorRuntime _runtime;
    private readonly IActorStore? _store;
    private readonly Outbox _outbox = new();
    private readonly SetAsideMessages _setAside = new();
    private readonly WorkMark _mark;
    private readonly bool _isKept;

    // Whether the actor handles the reply to a kind's request, while it handles a message.
    private Func<string, string, bool>? _wantsReply;

    // What an actor never saved starts from.
    private byte[]? _initial;

    // Null while what the store holds is unknown: before the first load, and after a save that failed.
    private (byte[] Json, ulong Revision)? _saved;

    public SavedState(object actor, ActorPath path, ActorRuntime runtime)
    {
        _isKept = actor is IStateful;
        if (_isKept && runtime.Store is null)
        {
            throw new InvalidOperationException($"'{path}' keeps its state, so its system or node must be given an {nameof(IActorStore)}.");
        }

        _actor = path;
        _runtime = runtime;
        _store = runtime.Store;
        _mark = new WorkMark(path, _isKept ? runtime.Store : null);
    }

    /// <summary>Gets a value indicating whether the actor's state is kept, but what is in the store is not known.</summary>
    public bool IsUnknown => _isKept && _saved is null;

    /// <summary>Gets the replies that the message being handled leaves for later.</summary>
    public OwedReplies Owed { get; } = new();

    /// <summary>Gets the messages the actor has set aside.</summary>
    public IReadOnlyList<SetAsideMessage> SetAside => _setAside.All;

    private bool HasWork => _outbox.HasMessages || _setAside.All.Count > 0;

    /// <summary>Tells whether a saved actor has messages to send, or set aside, without knowing its state.</summary>
    public static bool HasUnfinished(byte[] json)
    {
        try
        {
            using var document = JsonDocument.Parse(json, WireFrame.Strict);
            return SetAsideMessages.AreIn(document.RootElement) || Outbox.HasUnsent(json);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            // Unreadable, which starting the actor would say, so the first message to it does.
            return false;
        }
    }

    public bool HasHandled(CommandId? command) => command is not null && _commands.Contains(command);

    /// <returns>The reply to a command handled, if its sender wants one.</returns>
    public byte[]? ReplyTo(CommandId command) => _commands.ReplyTo(command);

    /// <summary>Finds a message sent that is not known to be handled.</summary>
    public UnsentMessage? FindUnsent(CommandId command) => _outbox.Find(command);

    /// <summary>Notes that a sender will not give a command again. That goes with a later save, as it is not worth one.</summary>
    public void FinishCommand(CommandId command, TimeSpan wait) => _commands.Finish(command, _runtime.Time.GetUtcNow() + Delivery.Extra(wait));

    /// <summary>Gives an actor the state last saved, loading it if that is not known.</summary>
    public async Task RestoreAsync(object actor)
    {
        if (actor is not IStateful stateful || _store is null)
        {
            return;
        }

        _initial ??= Write(stateful);
        if (_saved is null)
        {
            var stored = await _store.LoadAsync(_actor).ConfigureAwait(false);
            _saved = (stored?.Json ?? _initial, stored?.Revision ?? 0);
        }

        Read(stateful, _saved.Value.Json);
        if (HasWork)
        {
            await _mark.SetAsync().ConfigureAwait(false);
        }

        _outbox.Dispatch(_actor, _runtime.Sends);
    }

    /// <summary>Takes over a mark an earlier run left, so that this one removes it when it stops with nothing to finish.</summary>
    public Task TakeMarkAsync() => _mark.SetAsync();

    /// <summary>Adds a message to those saved, and then sent, when the handler running now is done.</summary>
    public void Send<TOther>(IActorRef<TOther> receiver, TOther message)
    {
        CheckCanSend();
        _outbox.Add(_actor, receiver, message, _wantsReply!, _runtime.Time); // Not null, as was just checked.
    }

    /// <summary>As <see cref="Send"/>, for a reply to an asker that was kept.</summary>
    public void SendReply(UnsentMessage reply)
    {
        CheckCanSend();
        _outbox.AddReply(_actor, reply, _runtime.Time);
    }

    /// <exception cref="InvalidOperationException">What the actor sends now would not be saved.</exception>
    public void CheckCanSend()
    {
        if (!_isKept || _runtime.Sends is null || _actor.Parent is not { Parent: null })
        {
            throw new InvalidOperationException(
                $"'{_actor}' cannot send a message that must arrive, as it must be saved first; only an {nameof(IStateful)} actor served by a node can.");
        }

        if (_wantsReply is null)
        {
            throw new InvalidOperationException($"'{_actor}' is not handling a message, so there is no save for this one to go with.");
        }
    }

    /// <summary>Saves that a request sent was handled, though its reply is to come later.</summary>
    public async Task AwaitReplyAsync(object actor, UnsentMessage request)
    {
        if (actor is IStateful stateful && _store is not null)
        {
            _outbox.Await(request);
            await SaveAsync(stateful, _store).ConfigureAwait(false);
        }
    }

    /// <summary>Saves that a message sent was handled, so it is not sent again.</summary>
    public async Task ForgetSentAsync(object actor, CommandId command)
    {
        if (actor is IStateful stateful && _store is not null)
        {
            _outbox.Remove(command.Source, command.Number);
            await SaveAsync(stateful, _store).ConfigureAwait(false);
        }
    }

    /// <summary>Runs the handler of the reply to a message sent, which is forgotten if that and the save succeed.</summary>
    public Task HandleReplyAsync(object actor, Func<ValueTask> handler, CommandId command, Func<string, string, bool> wantsReply) => HandleAsync(
        actor,
        () =>
        {
            _outbox.Remove(command.Source, command.Number);
            return handler();
        },
        null,
        wantsReply);

    /// <summary>Saves a message the actor fails to handle, and that it counts as handled.</summary>
    public async Task SetAsideAsync(object actor, SetAsideMessage message)
    {
        if (actor is IStateful stateful && _store is not null)
        {
            _commands.Add(message.Command);
            _setAside.Add(message);
            await SaveAsync(stateful, _store).ConfigureAwait(false);
        }
    }

    /// <summary>Runs the handler of a message set aside, which is one no longer if that and the save succeed.</summary>
    public Task HandleSetAsideAsync(object actor, Func<ValueTask> handler, SetAsideMessage message, Func<string, string, bool> wantsReply) => HandleAsync(
        actor,
        () =>
        {
            _setAside.Remove(message);
            return handler();
        },
        null,
        wantsReply);

    /// <summary>Runs a handler, then saves the state if it changed, then sends the replies and messages the handler made.</summary>
    /// <param name="actor">The actor, already restored.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="delivery">How the message it handles was delivered, if it is to be confirmed.</param>
    /// <param name="wantsReply">Tells whether the actor handles the reply to a request it sends, by its kind and name.</param>
    /// <param name="isLast">Whether the actor then stops.</param>
    public async Task HandleAsync(object actor, Func<ValueTask> handler, Delivery? delivery, Func<string, string, bool> wantsReply, bool isLast = false)
    {
        var command = delivery?.Command;
        if (actor is not IStateful stateful || _store is null)
        {
            // An actor started by another's handler would otherwise have its replies held by that one.
            HeldReplies.Hold(null);
            await handler().ConfigureAwait(false);
            return;
        }

        var replies = new HeldReplies();
        HeldReplies.Hold(replies);
        _wantsReply = wantsReply;
        Owed.Clear();
        try
        {
            await handler().ConfigureAwait(false);
            Owed.CheckHeldBy(stateful, _actor);
            if (command is not null)
            {
                _commands.Add(command, delivery?.Reply);
            }

            // Only then, so that a question, which changes nothing, is not a save.
            if (command is not null || isLast)
            {
                _commands.Tidy(_runtime.Time.GetUtcNow());
            }

            // Then nothing is left of the actor, and its state is deleted.
            if (isLast && _outbox.IsEmpty && Write(stateful, new Outbox()).AsSpan().SequenceEqual(_initial))
            {
                _outbox.StartOver();
            }

            await SaveAsync(stateful, _store).ConfigureAwait(false);
            if (command is not null || isLast)
            {
                _commands.DropNotices();
            }

            if (isLast && !HasWork)
            {
                await _mark.ClearAsync().ConfigureAwait(false);
            }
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

        _outbox.Dispatch(_actor, _runtime.Sends);
        replies.Release();
    }

    private async Task SaveAsync(IStateful actor, IActorStore store)
    {
        if (_saved is not { } saved)
        {
            throw new InvalidOperationException($"'{_actor}' was not restored before it was saved.");
        }

        var json = Write(actor);
        if (json.AsSpan().SequenceEqual(saved.Json))
        {
            return;
        }

        if (HasWork)
        {
            await _mark.SetAsync().ConfigureAwait(false);
        }

        _saved = null;
        if (json.AsSpan().SequenceEqual(_initial))
        {
            // It is as if it never handled anything, so it is not worth keeping.
            _saved = (json, await store.DeleteAsync(_actor, saved.Revision).ConfigureAwait(false) ?? throw Conflict(saved.Revision));
            return;
        }

        var revision = await store.SaveAsync(_actor, json, saved.Revision).ConfigureAwait(false)
            ?? throw Conflict(saved.Revision);
        _saved = (json, revision);
    }

    private ActorStateConflictException Conflict(ulong revision) =>
        new($"'{_actor}' was changed elsewhere since revision {revision}, so another copy of it is running.");

    private byte[] Write(IStateful actor, Outbox? outbox = null) => WireFrame.Write(json =>
    {
        json.WritePropertyName(State);
        actor.WriteState(new WireWriter(json));
        _commands.Write(json);
        (outbox ?? _outbox).Write(json);
        _setAside.Write(json);
    });

    private void Read(IStateful actor, byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        actor.ReadState(new WireReader(document.RootElement.GetProperty(State)));
        _commands.Read(document.RootElement);
        _outbox.Read(document.RootElement);
        _setAside.Read(document.RootElement);
    }
}
