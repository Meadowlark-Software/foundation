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
    private readonly IActorStore? _store;

    // What an actor never saved starts from.
    private byte[]? _initial;

    // Null while what the store holds is unknown: before the first load, and after a save that failed.
    private StoredState? _saved;

    public SavedState(object actor, ActorPath path, IActorStore? store)
    {
        if (actor is IStateful && store is null)
        {
            throw new InvalidOperationException($"'{path}' keeps its state, so its system or node must be given an {nameof(IActorStore)}.");
        }

        _actor = path;
        _store = store;
    }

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
    }

    /// <summary>Runs a handler, then saves the state if it changed, then sends the replies the handler made.</summary>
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
    }
}
