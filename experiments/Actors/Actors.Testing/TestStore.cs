using System.Text.Json;

namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>
/// States kept for one test. The first save of each durable message, of each reply to one and of each reminder is refused,
/// and the second is done but fails as if its answer was lost, so what it is of is handled again each time.
/// </summary>
internal sealed class TestStore : INodeStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, StoredState> _states = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Actor, CommandId Command, bool IsOwn), int> _faults = [];
    private readonly Dictionary<string, NodeClaim> _claims = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ulong> _marks = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failNext = new(StringComparer.Ordinal);

    private readonly TimeProvider _time;
    private ulong _lastMark;

    /// <param name="time">The clock reminders are due by.</param>
    public TestStore(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>Gets a value indicating whether any actor has sent a message that is not yet known to be handled, or has a reminder that is due.</summary>
    public bool HasUnsent
    {
        get
        {
            lock (_gate)
            {
                return _states.Values.Any(state => state.Json is { } json && HasUnsentOrDue(json));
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

    /// <summary>Keeps a state as if it was saved before the test.</summary>
    public void Restore(ActorPath actor, string state)
    {
        var json = WireFrame.Write(saved =>
        {
            saved.WritePropertyName(SavedState.State);
            saved.WriteRawValue(state);
            new HandledCommands().Write(saved);
        });
        lock (_gate)
        {
            if (!_states.TryAdd(actor.ToString(), new StoredState(json, 1)))
            {
                throw new InvalidOperationException($"'{actor}' has a state already; restore one before the first message to it.");
            }
        }
    }

    /// <summary>Finds what the actors of a kind keep, by their keys.</summary>
    public IReadOnlyDictionary<string, JsonElement> StatesOf(string kind)
    {
        var prefix = ActorPath.TopLevel(kind) + "/";
        lock (_gate)
        {
            return _states.Where(each => each.Key.StartsWith(prefix, StringComparison.Ordinal) && each.Value.Json is not null)
                .ToDictionary(each => each.Key[prefix.Length..], each => StateIn(each.Value.Json!), StringComparer.Ordinal); // Not null, as was just checked.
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

            var fault = FeedPosition.IsPath(path) ? 0 : CountFault(path, old?.Json, json);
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

    public ValueTask<ulong> ClaimAsync(NodeClaim claim)
    {
        lock (_gate)
        {
            _claims[claim.Node] = claim with { Revision = ++_lastMark };
            return ValueTask.FromResult(_lastMark);
        }
    }

    public ValueTask<ulong?> RenewAsync(NodeClaim claim)
    {
        lock (_gate)
        {
            if (_claims.GetValueOrDefault(claim.Node)?.Revision != claim.Revision)
            {
                return ValueTask.FromResult<ulong?>(null);
            }

            _claims[claim.Node] = claim with { Revision = ++_lastMark };
            return ValueTask.FromResult<ulong?>(_lastMark);
        }
    }

    public ValueTask<bool> ReleaseAsync(NodeClaim claim)
    {
        lock (_gate)
        {
            return ValueTask.FromResult(_claims.GetValueOrDefault(claim.Node)?.Revision == claim.Revision && _claims.Remove(claim.Node));
        }
    }

    public ValueTask<IReadOnlyList<NodeClaim>> ListAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return ValueTask.FromResult<IReadOnlyList<NodeClaim>>([.. _claims.Values]);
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
        // alone, as it has failed the test already. A reminder that goes before it is due was cancelled.
        var (handledBefore, ownBefore, asideBefore) = old is null ? ([], [], []) : Read(old);
        var (handled, own, aside) = Read(json);
        var saved = handled.Except(handledBefore).Except(aside).Except(asideBefore).Select(command => (path, command, false))
            .Concat(ownBefore.Except(own).Select(command => (path, command, true)))
            .ToList();
        if (saved is not [var first, ..])
        {
            return 0;
        }

        var fault = _faults.GetValueOrDefault(first) + 1;
        _faults[first] = fault;
        return fault;
    }

    private static JsonElement StateIn(byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        return document.RootElement.GetProperty(SavedState.State).Clone();
    }

    private bool HasUnsentOrDue(byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        return Outbox.HasUnsent(json) || Due(document.RootElement).Any();
    }

    private IEnumerable<CommandId> Due(JsonElement saved) => Reminders.In(saved).Where(reminder => reminder.Due <= _time.GetUtcNow()).Select(reminder => reminder.Command);

    private (CommandId[] Handled, CommandId[] Own, CommandId[] SetAside) Read(byte[] json)
    {
        using var document = JsonDocument.Parse(json, WireFrame.Strict);
        var handled = document.RootElement.GetProperty(HandledCommands.Commands).EnumerateObject().Select(each => new CommandId(each.Name, each.Value.GetUInt64()));
        var setAside = new SetAsideMessages();
        setAside.Read(document.RootElement);
        return ([.. handled], [.. Outbox.AwaitingReplies(document.RootElement), .. Due(document.RootElement)], [.. setAside.All.Select(message => message.Command)]);
    }
}
