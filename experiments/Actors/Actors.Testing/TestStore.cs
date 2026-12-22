using System.Text.Json;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// States kept for one test. The first save of each durable message is refused, and the second is done but fails as if
/// its answer was lost, so the message is handled again each time.
/// </summary>
internal sealed class TestStore : IActorStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, StoredState> _states = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Actor, CommandId Command), int> _faults = [];
    private readonly HashSet<string> _failNext = new(StringComparer.Ordinal);

    /// <summary>Gets a value indicating whether any actor has sent a message that is not yet known to be handled.</summary>
    public bool HasUnsent
    {
        get
        {
            lock (_gate)
            {
                return _states.Values.Any(state => Outbox.HasUnsent(state.Json));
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
            return _faults.GetValueOrDefault((actor.ToString(), command));
        }
    }

    public ValueTask<StoredState?> LoadAsync(ActorPath actor)
    {
        lock (_gate)
        {
            return ValueTask.FromResult(_states.GetValueOrDefault(actor.ToString()));
        }
    }

    public IAsyncEnumerable<string> ListKeysAsync(string kind, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            var prefix = ActorPath.TopLevel(kind) + "/";
            string[] keys = [.. _states.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)).Select(path => path[prefix.Length..])];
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
                throw new SimulatedFailureException($"The first save of a durable message to '{path}' is refused.");
            }

            _states[path] = new StoredState(json, revision + 1);
            return fault == 2
                ? throw new SimulatedFailureException($"The second save of a durable message to '{path}' is done, but its answer is lost.")
                : ValueTask.FromResult<ulong?>(revision + 1);
        }
    }

    /// <returns>Which save of a durable message this is, or 0 when it is of none.</returns>
    private int CountFault(string path, byte[]? old, byte[] json)
    {
        var before = old is null ? [] : CommandsIn(old);
        foreach (var command in CommandsIn(json).Except(before))
        {
            var fault = _faults.GetValueOrDefault((path, command)) + 1;
            _faults[(path, command)] = fault;
            return fault;
        }

        return 0;
    }

    private static CommandId[] CommandsIn(byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        return [.. document.RootElement.GetProperty(HandledCommands.Commands).EnumerateObject().Select(each => new CommandId(each.Name, each.Value.GetUInt64()))];
    }
}
