namespace Meadowlark.Foundation.Actors;

/// <summary>The children of one actor, or the top-level actors of a system: their names, starts and stops.</summary>
internal sealed class ActorChildren
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, IActorCell> _cells = new(StringComparer.Ordinal);
    private readonly ActorPath? _parentPath;
    private readonly IActorCell? _parent;
    private readonly ActorRuntime _runtime;
    private bool _closed;

    public ActorChildren(IActorCell? parent, ActorRuntime runtime)
    {
        _parentPath = parent?.Path;
        _parent = parent;
        _runtime = runtime;
    }

    /// <summary>Makes the actors of one kind, which sit under the kind's name but have no parent actor.</summary>
    public ActorChildren(ActorPath kind, ActorRuntime runtime)
    {
        _parentPath = kind;
        _runtime = runtime;
    }

    /// <summary>Gets a value indicating whether these are the actors of a kind, each started by the first message to it.</summary>
    public bool AreFoundByKey => _parent is null && _parentPath is not null;

    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return _cells.Count == 0;
            }
        }
    }

    public IActorRef<TMessage> Spawn<TMessage>(string name, Func<IActor<TMessage>> factory, SpawnOptions? options)
    {
        if (options?.IdleTimeout is not null)
        {
            throw new ArgumentException($"'{name}' cannot stop when idle, as only an actor served by a node is started again.", nameof(options));
        }

        var cell = Create(name, factory, options ?? SpawnOptions.Default);
        var path = cell.Path;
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

        cell.Start(after: Task.CompletedTask);
        return cell;
    }

    /// <summary>Finds the actor of a name, starting it if none is running.</summary>
    /// <returns>The actor, or <see langword="null"/> once closed.</returns>
    public MailboxActorCell<TMessage>? FindOrSpawn<TMessage>(string name, Func<IActorRole<TMessage>> factory, SpawnOptions options, ActorKind<TMessage> kind)
    {
        lock (_gate)
        {
            if (_cells.TryGetValue(name, out var running) && !running.IsEnding)
            {
                // Every name here is of one kind, so of one protocol.
                return (MailboxActorCell<TMessage>)running;
            }

            if (_closed)
            {
                return null;
            }

            // It takes messages at once, but starts only when the one it replaces is done, so two never run together.
            var cell = Create(name, factory, options, kind);
            _cells[name] = cell;
            cell.Start(after: running?.Terminated ?? Task.CompletedTask);
            return cell;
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

    /// <summary>Has some stop, without waiting for them.</summary>
    /// <returns>Those, and when each has stopped.</returns>
    public IReadOnlyList<(ActorPath Actor, Task Stopped)> StopWhere(Func<ActorPath, bool> isToStop)
    {
        IActorCell[] cells;
        lock (_gate)
        {
            cells = [.. _cells.Values.Where(cell => isToStop(cell.Path))];
        }

        foreach (var cell in cells)
        {
            cell.RequestStop();
        }

        return [.. cells.Select(cell => (cell.Path, cell.Terminated))];
    }

    public void Escalate(Exception error) => _parent?.Supervise(error);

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

    private MailboxActorCell<TMessage> Create<TMessage>(string name, Func<IActorRole<TMessage>> factory, SpawnOptions options, ActorKind<TMessage>? kind = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MailboxCapacity, nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.SetAsideAfter ?? 1, nameof(options));
        var path = _parentPath?.Child(name) ?? ActorPath.TopLevel(name);
        return new MailboxActorCell<TMessage>(new ActorInstance<TMessage>(path, factory, kind, _runtime, options.SetAsideAfter), options, _runtime, this);
    }
}
