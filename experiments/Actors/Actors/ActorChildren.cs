namespace Meadowlark.Foundation.Actors;

/// <summary>The children of one actor, or the top-level actors of a system: their names, starts and stops.</summary>
internal sealed class ActorChildren
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, IActorCell> _cells = new(StringComparer.Ordinal);
    private readonly ActorPath? _parentPath;
    private readonly IActorCell? _parent;
    private readonly TimeProvider _time;
    private bool _closed;

    public ActorChildren(IActorCell? parent, TimeProvider time)
    {
        _parentPath = parent?.Path;
        _parent = parent;
        _time = time;
    }

    /// <summary>Makes the actors of one kind, which sit under the kind's name but have no parent actor.</summary>
    public ActorChildren(ActorPath kind, TimeProvider time)
    {
        _parentPath = kind;
        _time = time;
    }

    public IActorRef<TMessage> Spawn<TMessage>(string name, Func<IActor<TMessage>> factory, SpawnOptions? options)
    {
        var path = _parentPath?.Child(name) ?? ActorPath.TopLevel(name);
        var resolved = options ?? SpawnOptions.Default;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(resolved.MailboxCapacity, nameof(options));

        var cell = new MailboxActorCell<TMessage>(path, factory, resolved, _time, this);
        lock (_gate)
        {
            if (_closed)
            {
                throw new InvalidOperationException($"'{path}' cannot start, because its parent is stopping.");
            }

            if (!_cells.TryAdd(name, cell))
            {
                throw new InvalidOperationException($"'{path}' cannot start, because an actor of that name is running.");
            }
        }

        cell.Start();
        return cell;
    }

    /// <summary>Finds the actor of a name, starting it if none is running.</summary>
    /// <returns>The actor, or <see langword="null"/> once closed.</returns>
    public IActorRef<TMessage>? FindOrSpawn<TMessage>(string name, Func<IActor<TMessage>> factory, SpawnOptions options)
    {
        lock (_gate)
        {
            if (_cells.TryGetValue(name, out var running))
            {
                // Every name here is of one kind, so of one protocol.
                return (IActorRef<TMessage>)running;
            }

            return _closed ? null : Spawn(name, factory, options);
        }
    }

    public void Remove(IActorCell cell)
    {
        lock (_gate)
        {
            if (_cells.TryGetValue(cell.Path.Name, out var current) && ReferenceEquals(current, cell))
            {
                _cells.Remove(cell.Path.Name);
            }
        }
    }

    public void Escalate(Exception error) => _parent?.EscalateFromChild(error);

    /// <param name="close">Whether to refuse later spawns: <see langword="true"/> when the parent stops, not when it restarts.</param>
    public async Task StopAllAsync(bool close)
    {
        IActorCell[] cells;
        lock (_gate)
        {
            _closed |= close;
            cells = [.. _cells.Values];
        }

        foreach (var cell in cells)
        {
            cell.RequestStop();
        }

        await Task.WhenAll(cells.Select(cell => cell.Terminated)).ConfigureAwait(false);
    }
}
