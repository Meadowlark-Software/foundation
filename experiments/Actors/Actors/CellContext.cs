namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's handlers are given: its children, watches, timers, work and saved sends.</summary>
internal sealed class CellContext<TMessage> : IActorContext<TMessage>, IGivenEvent
{
    private readonly Lock _gate = new();
    private readonly HashSet<ActorTimer> _timers = [];
    private readonly MailboxActorCell<TMessage> _cell;
    private readonly ActorChildren _children;
    private readonly WatchList _watches;
    private readonly SavedState _state;
    private readonly KeptAskers<TMessage> _askers;
    private readonly ActorKind<TMessage>? _kind;
    private readonly ActorWork<TMessage> _work;

    public CellContext(MailboxActorCell<TMessage> cell, ActorChildren children, WatchList watches, (SavedState State, KeptAskers<TMessage> Askers, ActorKind<TMessage>? Kind) saved)
    {
        _cell = cell;
        _work = new ActorWork<TMessage>(cell);
        _children = children;
        _watches = watches;
        (_state, _askers, _kind) = saved;
    }

    public IActorRef<TMessage> Self => _cell;

    public TimeProvider Time => _cell.Time;

    public CancellationToken Stopping => _cell.Stopping;

    /// <summary>Gets where the reply to the message being handled goes, if it was asked.</summary>
    public object? Asker { get; private set; }

    public CommandId? Command { get; private set; }

    public GivenEvent? Event { get; private set; }

    /// <summary>Gets a value indicating whether the actor started or watches nothing that a stop would end.</summary>
    public bool IsFree
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count == 0 && _work.IsEmpty && _children.IsEmpty && _watches.IsEmpty;
            }
        }
    }

    public IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null) =>
        _children.Spawn(name, factory, options);

    public void Send<TOther>(IActorRef<TOther> actor, TOther message) => _state.Send(actor, message);

    public void Publish<TEvent, TKey>(EventStream<TEvent, TKey> stream, TEvent published)
    {
        _state.CheckCanSend();
        if (_kind is not ActorKind<TMessage, TKey>)
        {
            throw new InvalidOperationException($"'{_cell.Path}' cannot publish to '{stream.Name}', whose events are about a {typeof(TKey).Name}, which its own key is not.");
        }

        // Keys of one type are written alike for a kind and a stream.
        _state.Publish(UnsentMessage.Event(stream.Name, _cell.Path.Name, stream.Encode(published), Time.GetUtcNow()));
    }

    public IReplyTo<TReply> ReplyTo<TReply>(IRequest<TReply> request) => Asker is null ? new NoAsker<TReply>() : (IReplyTo<TReply>)Asker;

    public Asker<TReply> AskerOf<TReply>(IRequest<TReply> request) => _askers.Keep(ReplyTo(request));

    public void Reply<TReply>(Asker<TReply> asker, TReply reply) => _askers.Reply(asker, reply);

    public void Remind(TMessage message, TimeSpan delay) => _state.Work.Reminders.Set(_cell.Path, Encode(message), Time.GetUtcNow() + delay);

    public void CancelReminder(TMessage message) => _state.Work.Reminders.Cancel(Encode(message));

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

    public void Run<TResult>(Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed = null) =>
        _work.Run(work, done, failed);

    public void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work) => _work.Run(replyTo, work);

    /// <summary>Notes what is handled next.</summary>
    public void Begin(object? asker, CommandId? command, GivenEvent? given = null)
    {
        (Asker, Command, Event) = (asker, command, given);
        _askers.Begin();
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

    private byte[] Encode(TMessage message)
    {
        _state.CheckCanSend();
        return _kind!.Encode(message); // Not null, as only one found by its kind passes the check.
    }

    private void Forget(ActorTimer timer)
    {
        lock (_gate)
        {
            _timers.Remove(timer);
        }
    }
}
