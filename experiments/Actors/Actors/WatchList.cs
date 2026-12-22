namespace Meadowlark.Foundation.Actors;

/// <summary>The actors watching one actor, and those it watches.</summary>
internal sealed class WatchList
{
    private readonly Lock _gate = new();
    private readonly HashSet<IActorCell> _watchers = [];
    private readonly HashSet<IActorCell> _watched = [];
    private bool _closed;

    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return _watchers.Count == 0 && _watched.Count == 0;
            }
        }
    }

    public static IActorCell CellOf<TMessage>(IActorRef<TMessage> actor) =>
        actor as IActorCell
        ?? throw new ArgumentException($"'{actor.Path}' is a {actor.GetType()}, not an actor this runtime started.", nameof(actor));

    public bool AddWatcher(IActorCell watcher)
    {
        lock (_gate)
        {
            if (_closed)
            {
                return false;
            }

            _watchers.Add(watcher);
            return true;
        }
    }

    public void RemoveWatcher(IActorCell watcher)
    {
        lock (_gate)
        {
            _watchers.Remove(watcher);
        }
    }

    public void Watch(IActorCell self, IActorCell other)
    {
        lock (_gate)
        {
            _watched.Add(other);
        }

        if (!other.AddWatcher(self))
        {
            self.PostSignal(new Signal.Terminated(other.Path));
        }
    }

    public void Unwatch(IActorCell self, IActorCell other)
    {
        lock (_gate)
        {
            _watched.Remove(other);
        }

        other.RemoveWatcher(self);
    }

    /// <summary>Tells every watcher that <paramref name="self"/> has stopped, and stops watching the others.</summary>
    public void Close(IActorCell self)
    {
        IActorCell[] watchers;
        IActorCell[] watched;
        lock (_gate)
        {
            _closed = true;
            watchers = [.. _watchers];
            watched = [.. _watched];
            _watchers.Clear();
            _watched.Clear();
        }

        foreach (var other in watched)
        {
            other.RemoveWatcher(self);
        }

        foreach (var watcher in watchers)
        {
            watcher.PostSignal(new Signal.Terminated(self.Path));
        }
    }
}
