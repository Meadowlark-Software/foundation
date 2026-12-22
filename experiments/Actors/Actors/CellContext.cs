namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's handlers are given: its children, watches, timers and saved sends.</summary>
internal sealed class CellContext<TMessage> : IActorContext<TMessage>
{
    private readonly Lock _gate = new();
    private readonly HashSet<ActorTimer> _timers = [];
    private readonly MailboxActorCell<TMessage> _cell;
    private readonly ActorChildren _children;
    private readonly WatchList _watches;
    private readonly SavedState _state;

    public CellContext(MailboxActorCell<TMessage> cell, ActorChildren children, WatchList watches, SavedState state)
    {
        _cell = cell;
        _children = children;
        _watches = watches;
        _state = state;
    }

    public IActorRef<TMessage> Self => _cell;

    public TimeProvider Time => _cell.Time;

    public CancellationToken Stopping => _cell.Stopping;

    /// <summary>Gets a value indicating whether the actor started or watches nothing that a stop would end.</summary>
    public bool IsFree
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count == 0 && _children.IsEmpty && _watches.IsEmpty;
            }
        }
    }

    public IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null) =>
        _children.Spawn(name, factory, options);

    public void Send<TOther>(IActorRef<TOther> actor, TOther message) => _state.Send(actor, message);

    public void Watch<TOther>(IActorRef<TOther> other) => _watches.Watch(_cell, WatchList.CellOf(other));

    public void Unwatch<TOther>(IActorRef<TOther> other) => _watches.Unwatch(_cell, WatchList.CellOf(other));

    public ITimer Schedule(TMessage message, TimeSpan delay, TimeSpan? period = null)
    {
        // A tick that finds the mailbox full or the actor stopped is dropped, as a timer cannot wait.
        var timer = new ActorTimer(Forget);
        lock (_gate)
        {
            _timers.Add(timer);
        }

        // Told before the timer is forgotten, so the actor is not taken for idle in between.
        timer.Start(Time, () => _cell.Tell(message), delay, period);
        return timer;
    }

    public void Stop() => _cell.RequestStop();

    public async Task StopTimersAsync()
    {
        ActorTimer[] timers;
        lock (_gate)
        {
            timers = [.. _timers];
            _timers.Clear();
        }

        foreach (var timer in timers)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }
    }

    private void Forget(ActorTimer timer)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
        }
    }
}
