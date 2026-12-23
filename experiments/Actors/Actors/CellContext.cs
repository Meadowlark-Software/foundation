namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's handlers are given: its children, watches, timers, work and saved sends.</summary>
internal sealed class CellContext<TMessage> : IActorContext<TMessage>
{
    private readonly Lock _gate = new();
    private readonly HashSet<ActorTimer> _timers = [];
    private readonly MailboxActorCell<TMessage> _cell;
    private readonly ActorChildren _children;
    private readonly WatchList _watches;
    private readonly SavedState _state;
    private readonly KeptAskers<TMessage> _askers;
    private int _working;

    public CellContext(MailboxActorCell<TMessage> cell, ActorChildren children, WatchList watches, (SavedState State, KeptAskers<TMessage> Askers) saved)
    {
        _cell = cell;
        _children = children;
        _watches = watches;
        (_state, _askers) = saved;
    }

    public IActorRef<TMessage> Self => _cell;

    public TimeProvider Time => _cell.Time;

    public CancellationToken Stopping => _cell.Stopping;

    /// <summary>Gets where the reply to the message being handled goes, if it was asked.</summary>
    public object? Asker { get; private set; }

    public CommandId? Command { get; private set; }

    /// <summary>Gets a value indicating whether the actor started or watches nothing that a stop would end.</summary>
    public bool IsFree
    {
        get
        {
            lock (_gate)
            {
                return _timers.Count == 0 && _working == 0 && _children.IsEmpty && _watches.IsEmpty;
            }
        }
    }

    public IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null) =>
        _children.Spawn(name, factory, options);

    public void Send<TOther>(IActorRef<TOther> actor, TOther message) => _state.Send(actor, message);

    public IReplyTo<TReply> ReplyTo<TReply>(IRequest<TReply> request) => Asker is null ? new NoAsker<TReply>() : (IReplyTo<TReply>)Asker;

    public Asker<TReply> Keep<TReply>(IReplyTo<TReply> replyTo) => _askers.Keep(replyTo);

    public void Reply<TReply>(Asker<TReply> asker, TReply reply) => _askers.Reply(asker, reply);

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
        HeldReplies.Send(() => Start(() => WorkAsync(work, done, failed)));

    public void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work)
    {
        if (replyTo is ISavedReplyTo)
        {
            throw new InvalidOperationException(
                "A request that came by Send cannot be replied to by work beside the actor, which a crash would lose; await the work in the handler instead, or Keep who sent it in the state.");
        }

        HeldReplies.Send(() =>
        {
            // Only now is the reply the work's to give: had the handler failed before, there would be no work.
            var channel = replyTo is ReplyChannel<TReply> asked ? asked.HandOver() : replyTo;
            Start(() => ReplyAsync(channel, work));
        },
        dropped: () => (replyTo as IReplyChannel)?.Refuse(WireAnswer.Failed));
    }

    /// <summary>Notes what is handled next.</summary>
    public void Begin(object? asker, CommandId? command) => (Asker, Command) = (asker, command);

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

    /// <param name="work">Tells the actor of any failure, so its task is not observed.</param>
    private void Start(Func<Task> work)
    {
        lock (_gate)
        {
            _working++;
        }

        _ = Task.Run(async () =>
        {
            await work().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

            // After the actor was told, so it is not taken for idle in between.
            lock (_gate)
            {
                _working--;
            }
        });
    }

    private async Task ReplyAsync<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work)
    {
        try
        {
            replyTo.Reply(await work(Stopping).ConfigureAwait(false));
        }
#pragma warning disable CA1031 // Whatever the work throws is the actor's to deal with, once the asker knows.
        catch (Exception error)
#pragma warning restore CA1031
        {
            // Supervised first, so what the asker sends once it knows is handled after that.
            if (error is not OperationCanceledException || !Stopping.IsCancellationRequested)
            {
                _cell.Supervise(error);
            }

            (replyTo as IReplyChannel)?.Refuse(WireAnswer.Failed);
        }
    }

    private async Task WorkAsync<TResult>(
        Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed)
    {
        try
        {
            await _cell.TellAsync(done(await work(Stopping).ConfigureAwait(false)), Stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Stopping.IsCancellationRequested)
        {
            // The actor is stopping, so there is nobody to tell.
        }
#pragma warning disable CA1031 // Whatever the work throws is the actor's to deal with.
        catch (Exception error)
#pragma warning restore CA1031
        {
            await TellFailureAsync(error, failed).ConfigureAwait(false);
        }
    }

    private async Task TellFailureAsync(Exception error, Func<Exception, TMessage>? failed)
    {
        if (failed is null)
        {
            _cell.Supervise(error);
            return;
        }

        try
        {
            await _cell.TellAsync(failed(error), Stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Stopping.IsCancellationRequested)
        {
            // As above.
        }
#pragma warning disable CA1031 // The message could not be made, which would otherwise be lost along with the failure.
        catch (Exception broken)
#pragma warning restore CA1031
        {
            _cell.Supervise(new AggregateException(error, broken));
        }
    }
}
