using System.Text.Json;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// States kept for one test. The first save of each durable message, and of each reply to one, is refused, and the second
/// is done but fails as if its answer was lost, so the message or reply is handled again each time.
/// </summary>
internal sealed class TestStore : IActorStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, StoredState> _states = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Actor, CommandId Command, bool IsReply), int> _faults = [];
    private readonly Dictionary<string, ulong> _marks = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failNext = new(StringComparer.Ordinal);

    private ulong _lastMark;

    /// <summary>Gets a value indicating whether any actor has sent a message that is not yet known to be handled.</summary>
    public bool HasUnsent
    {
        get
        {
            lock (_gate)
            {
                return _states.Values.Any(state => state.Json is { } json && Outbox.HasUnsent(json));
            }
        }
    }

    public void FailNextSave(ActorPath actor)
    {
        lock (_gate)
        {
            _failNext.Add(actor.ToString());
        }
    }

    /// <summary>Counts the saves of a durable message that were made to fail.</summary>
    public int FaultsOf(ActorPath actor, CommandId command)
    {
        lock (_gate)
        {
            return _faults.GetValueOrDefault((actor.ToString(), command, false));
        }
    }

    public ValueTask<StoredState?> LoadAsync(ActorPath actor)
    {
        lock (_gate)
        {
            return ValueTask.FromResult(_states.GetValueOrDefault(actor.ToString()));
        }
    }

    public IAsyncEnumerable<string> ListMarkedAsync(string kind, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var prefix = ActorPath.TopLevel(kind) + "/";
            string[] keys = [.. _marks.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)).Select(path => path[prefix.Length..])];
            return keys.ToAsyncEnumerable();
        }
    }

    public ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision)
    {
        lock (_gate)
        {
            var path = actor.ToString();
            if (_failNext.Remove(path))
            {
                throw new SimulatedFailureException($"The test had this save of '{path}' fail.");
            }

            var old = _states.GetValueOrDefault(path);
            if ((old?.Revision ?? 0) != revision)
            {
                return ValueTask.FromResult<ulong?>(null);
            }

            var fault = CountFault(path, old?.Json, json);
            if (fault == 1)
            {
                throw new SimulatedFailureException($"The first save of a durable message or reply to '{path}' is refused.");
            }

            _states[path] = new StoredState(json, revision + 1);
            return fault == 2
                ? throw new SimulatedFailureException($"The second save of a durable message or reply to '{path}' is done, but its answer is lost.")
                : ValueTask.FromResult<ulong?>(revision + 1);
        }
    }

    public ValueTask<ulong?> DeleteAsync(ActorPath actor, ulong revision)
    {
        lock (_gate)
        {
            var path = actor.ToString();
            if (_states.GetValueOrDefault(path)?.Revision != revision)
            {
                return ValueTask.FromResult<ulong?>(null);
            }

            _states[path] = new StoredState(null, revision + 1);
            return ValueTask.FromResult<ulong?>(revision + 1);
        }
    }

    public ValueTask<ulong> MarkAsync(ActorPath actor)
    {
        lock (_gate)
        {
            var path = actor.ToString();
            return ValueTask.FromResult(_marks[path] = ++_lastMark);
        }
    }

    public ValueTask<bool> IsMarkedAsync(ActorPath actor, ulong mark)
    {
        lock (_gate)
        {
            return ValueTask.FromResult(_marks.GetValueOrDefault(actor.ToString()) == mark);
        }
    }

    public ValueTask UnmarkAsync(ActorPath actor, ulong mark)
    {
        lock (_gate)
        {
            var path = actor.ToString();
            if (_marks.GetValueOrDefault(path) == mark)
            {
                _marks.Remove(path);
            }

            return ValueTask.CompletedTask;
        }
    }

    /// <returns>Which save of a durable message or reply this is, or 0 when it is of none.</returns>
    private int CountFault(string path, byte[]? old, byte[] json)
    {
        // A command appears once it is handled, and a request whose reply is wanted goes once that is. One set aside is left
        // alone, as it has failed the test already.
        var (handledBefore, awaitedBefore, asideBefore) = old is null ? ([], [], []) : Read(old);
        var (handled, awaited, aside) = Read(json);
        var saved = handled.Except(handledBefore).Except(aside).Except(asideBefore).Select(command => (path, command, false))
            .Concat(awaitedBefore.Except(awaited).Select(command => (path, command, true)))
            .ToList();
        if (saved is not [var first, ..])
        {
            return 0;
        }

        var fault = _faults.GetValueOrDefault(first) + 1;
        _faults[first] = fault;
        return fault;
    }

    private static (CommandId[] Handled, CommandId[] AwaitingReplies, CommandId[] SetAside) Read(byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        var handled = document.RootElement.GetProperty(HandledCommands.Commands).EnumerateObject().Select(each => new CommandId(each.Name, each.Value.GetUInt64()));
        var setAside = new SetAsideMessages();
        setAside.Read(document.RootElement);
        return ([.. handled], [.. Outbox.AwaitingReplies(document.RootElement)], [.. setAside.All.Select(message => message.Command)]);
    }
}
