namespace Meadowlark.Foundation.Actors;

/// <summary>
/// One actor: the loop that handles its mailbox one envelope at a time, its supervision and its place in the hierarchy.
/// It is also the actor's address and the context its handlers are given.
/// </summary>
internal sealed class MailboxActorCell<TMessage> : IActorCell, IActorRef<TMessage>, IActorContext<TMessage>
{
    private readonly TaskCompletionSource _terminated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly WatchList _watches = new();
    private readonly Lock _timersGate = new();
    private readonly List<ITimer> _timers = [];
    private readonly Mailbox<TMessage> _mailbox;
    private readonly Func<IActor<TMessage>> _factory;
    private readonly SpawnOptions _options;
    private readonly ActorChildren _siblings;
    private readonly ActorChildren _children;
    private readonly RestartBudget _restarts;
    private IActor<TMessage> _actor;

    public MailboxActorCell(
        ActorPath path, Func<IActor<TMessage>> factory, SpawnOptions options, TimeProvider time, ActorChildren siblings)
    {
        Path = path;
        Time = time;
        _factory = factory;
        _options = options;
        _siblings = siblings;
        _mailbox = new Mailbox<TMessage>(options.MailboxCapacity);
        _children = new ActorChildren(this, time);
        _restarts = new RestartBudget(time);
        _actor = factory();
    }

    public ActorPath Path { get; }

    public TimeProvider Time { get; }

    public IActorRef<TMessage> Self => this;

    public CancellationToken Stopping => _mailbox.Stopping;

    public Task Terminated => _terminated.Task;

    public void Start()
    {
        PostSignal(new Signal.Started());
        // RunAsync catches everything and reports it through Terminated, so the task itself is not observed.
        _ = Task.Run(RunAsync);
    }

    public TellOutcome Tell(TMessage message) => _mailbox.Tell(message);

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) =>
        _mailbox.TellAsync(message, null, cancellationToken);

    public async ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(timeout ?? _options.ReplyTimeout, Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var handled = new TaskCompletionSource<DeliveryOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var told = await _mailbox.TellAsync(message, handled, wait.Token).ConfigureAwait(false);
            return told is TellOutcome.Accepted
                ? await handled.Task.WaitAsync(wait.Token).ConfigureAwait(false)
                : new DeliveryOutcome.NotAccepted(told);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new DeliveryOutcome.TimedOut();
        }
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(
        Func<IReplyTo<TReply>, TMessage> request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync(this, request, timeout ?? _options.ReplyTimeout, Time, cancellationToken);

    public IActorRef<TChild> Spawn<TChild>(string name, Func<IActor<TChild>> factory, SpawnOptions? options = null) =>
        _children.Spawn(name, factory, options);

    public void Watch<TOther>(IActorRef<TOther> other) => _watches.Watch(this, WatchList.CellOf(other));

    public void Unwatch<TOther>(IActorRef<TOther> other) => _watches.Unwatch(this, WatchList.CellOf(other));

    public ITimer Schedule(TMessage message, TimeSpan delay, TimeSpan? period = null)
    {
        // A tick that finds the mailbox full or the actor stopped is dropped, as a timer cannot wait.
        var timer = Time.CreateTimer(_ => Tell(message), null, delay, period ?? Timeout.InfiniteTimeSpan);
        lock (_timersGate)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    public void Stop() => RequestStop();

    public void RequestStop() => _mailbox.RequestStop();

    public void PostSignal(Signal signal) => _mailbox.Post(new Envelope<TMessage>.SystemSignal(signal));

    public void EscalateFromChild(Exception error) => _mailbox.Post(new Envelope<TMessage>.ChildEscalated(error));

    public bool AddWatcher(IActorCell watcher) => _watches.AddWatcher(watcher);

    public void RemoveWatcher(IActorCell watcher) => _watches.RemoveWatcher(watcher);

    private async Task RunAsync()
    {
        Exception? failure = null;
        try
        {
            await foreach (var envelope in _mailbox.ReadUntilStopAsync().ConfigureAwait(false))
            {
                await HandleAsync(envelope).ConfigureAwait(false);
            }
        }
#pragma warning disable CA1031 // A failure of a supervision strategy or a factory is a bug, reported through Terminated.
        catch (Exception error)
#pragma warning restore CA1031
        {
            failure = error;
            RequestStop();
        }

        try
        {
            await FinishAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // As above, for the actor's handling of its last signal.
        catch (Exception error)
#pragma warning restore CA1031
        {
            failure ??= error;
        }

        _mailbox.Close();
        _watches.Close(this);
        _siblings.Remove(this);
        if (failure is null)
        {
            _terminated.SetResult();
        }
        else
        {
            _terminated.SetException(failure);
        }
    }

    private async Task HandleAsync(Envelope<TMessage> envelope)
    {
        try
        {
            switch (envelope)
            {
                case Envelope<TMessage>.Message message:
                    await _actor.Receive(message.Value, this).ConfigureAwait(false);
                    message.Handled?.SetResult(new DeliveryOutcome.Handled());
                    break;
                case Envelope<TMessage>.SystemSignal signal:
                    await _actor.OnSignal(signal.Signal, this).ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.ChildEscalated escalated:
                    await SuperviseAsync(escalated.Error).ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.StopRequested:
                    break;
            }
        }
#pragma warning disable CA1031 // Whatever a handler throws is the supervision strategy's to judge.
        catch (Exception error)
#pragma warning restore CA1031
        {
            // Told first, so a sender learns of the failure even if supervising it fails.
            (envelope as Envelope<TMessage>.Message)?.Handled?.SetResult(new DeliveryOutcome.Failed());
            await SuperviseAsync(error).ConfigureAwait(false);
        }
    }

    private async Task SuperviseAsync(Exception error)
    {
        switch (_options.Supervision(Path, error))
        {
            case SupervisorDirective.Resume:
                break;
            case SupervisorDirective.Restart restart when _restarts.TryTake(restart):
                await _children.StopAllAsync(close: false).ConfigureAwait(false);
                _actor = _factory();
                await HandleAsync(new Envelope<TMessage>.SystemSignal(new Signal.Restarted(error))).ConfigureAwait(false);
                break;
            case SupervisorDirective.Restart:
            case SupervisorDirective.Stop:
                RequestStop();
                break;
            case SupervisorDirective.Escalate:
                RequestStop();
                _siblings.Escalate(error);
                break;
        }
    }

    private async Task FinishAsync()
    {
        await _children.StopAllAsync(close: true).ConfigureAwait(false);

        ITimer[] timers;
        lock (_timersGate)
        {
            timers = [.. _timers];
            _timers.Clear();
        }

        foreach (var timer in timers)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }

        await _actor.OnSignal(new Signal.Stopping(), this).ConfigureAwait(false);
    }
}
