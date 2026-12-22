using System.Text.Json;

namespace Meadowlark.Foundation.Actors;

/// <summary>One actor's state as last saved, and the durable commands it has handled.</summary>
/// <remarks>For an actor that keeps no state, it runs the handlers and does nothing else.</remarks>
internal sealed class SavedState
{
    private const string State = "state";
    private const string Commands = "commands";

    private readonly Dictionary<string, ulong> _commands = new(StringComparer.Ordinal);
    private readonly ActorPath _actor;
    private readonly ActorRuntime _runtime;
    private readonly IActorStore? _store;
    private readonly Outbox _outbox = new();
    private readonly bool _isKept;
    private bool _isHandling;

    // What an actor never saved starts from.
    private byte[]? _initial;

    // Null while what the store holds is unknown: before the first load, and after a save that failed.
    private StoredState? _saved;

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
    }

    /// <summary>Gets a value indicating whether the actor's state is kept, but what is in the store is not known.</summary>
    public bool IsUnknown => _isKept && _saved is null;

    public bool HasHandled(CommandId? command) =>
        command is not null && _commands.TryGetValue(command.Source, out var last) && command.Number <= last;

    /// <summary>Gives an actor the state last saved, loading it if that is not known.</summary>
    public async Task RestoreAsync(object actor)
    {
        if (actor is not IStateful stateful || _store is null)
        {
            return;
        }

        _initial ??= Write(stateful);
        _saved ??= await _store.LoadAsync(_actor).ConfigureAwait(false) ?? new StoredState(_initial, 0);
        Read(stateful, _saved.Json);
        _outbox.Dispatch(_actor, _runtime.Sends);
    }

    /// <summary>Adds a message to those saved, and then sent, when the handler running now is done.</summary>
    public void Send<TOther>(IActorRef<TOther> receiver, TOther message)
    {
        if (!_isKept || _runtime.Sends is null || _actor.Parent is not { Parent: null })
        {
            throw new InvalidOperationException(
                $"'{_actor}' cannot send a message that must arrive, as it must be saved first; only an {nameof(IStateful)} actor served by a node can.");
        }

        if (!_isHandling)
        {
            throw new InvalidOperationException($"'{_actor}' is not handling a message, so there is no save for this one to go with.");
        }

        _outbox.Add(_actor, receiver, message, _runtime.Time);
    }

    /// <summary>Saves that a message sent was handled, so it is not sent again.</summary>
    public async Task ForgetSentAsync(object actor, CommandId command)
    {
        if (actor is IStateful stateful && _store is not null)
        {
            _outbox.Remove(command.Source, command.Number);
            await SaveAsync(stateful, _store, null).ConfigureAwait(false);
        }
    }

    /// <summary>Runs a handler, then saves the state if it changed, then sends the replies and messages the handler made.</summary>
    /// <param name="actor">The actor, already restored.</param>
    /// <param name="handler">The handler.</param>
    /// <param name="command">Which durable command it handles, if one.</param>
    public async Task HandleAsync(object actor, Func<ValueTask> handler, CommandId? command)
    {
        if (actor is not IStateful stateful || _store is null)
        {
            // An actor started by another's handler would otherwise have its replies held by that one.
            HeldReplies.Hold(null);
            await handler().ConfigureAwait(false);
            return;
        }

        var replies = new HeldReplies();
        HeldReplies.Hold(replies);
        _isHandling = true;
        try
        {
            await handler().ConfigureAwait(false);
            await SaveAsync(stateful, _store, command).ConfigureAwait(false);
        }
        catch
        {
            replies.Drop();
            throw;
        }
        finally
        {
            _isHandling = false;
        }

        _outbox.Dispatch(_actor, _runtime.Sends);
        replies.Release();
    }

    private async Task SaveAsync(IStateful actor, IActorStore store, CommandId? command)
    {
        if (_saved is not { } saved)
        {
            throw new InvalidOperationException($"'{_actor}' was not restored before it was saved.");
        }

        if (command is not null)
        {
            _commands[command.Source] = command.Number;
        }

        var json = Write(actor);
        if (json.AsSpan().SequenceEqual(saved.Json))
        {
            return;
        }

        _saved = null;
        var revision = await store.SaveAsync(_actor, json, saved.Revision).ConfigureAwait(false)
            ?? throw new ActorStateConflictException(
                $"'{_actor}' was changed elsewhere since revision {saved.Revision}, so another copy of it is running.");
        _saved = new StoredState(json, revision);
    }

    private byte[] Write(IStateful actor) => WireFrame.Write(json =>
    {
        json.WritePropertyName(State);
        actor.WriteState(new WireWriter(json, new NoReplies()));
        json.WriteStartObject(Commands);
        foreach (var (source, number) in _commands)
        {
            json.WriteNumber(source, number);
        }

        json.WriteEndObject();
        _outbox.Write(json);
    });

    private void Read(IStateful actor, byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        actor.ReadState(new WireReader(document.RootElement.GetProperty(State), new NoReplies()));
        _commands.Clear();
        foreach (var command in document.RootElement.GetProperty(Commands).EnumerateObject())
        {
            _commands[command.Name] = command.Value.GetUInt64();
        }

        _outbox.Read(document.RootElement);
    }
}
