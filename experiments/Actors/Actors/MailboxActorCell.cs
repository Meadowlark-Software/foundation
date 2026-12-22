namespace Meadowlark.Foundation.Actors;

/// <summary>
/// One actor: the loop that handles its mailbox one envelope at a time, its supervision and its place in the hierarchy.
/// It is also the actor's address.
/// </summary>
internal sealed class MailboxActorCell<TMessage> : IActorCell, IActorRef<TMessage>
{
    private static readonly TimeSpan DefaultIdleTimeout = TimeSpan.FromMinutes(10);

    private readonly TaskCompletionSource _terminated = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly WatchList _watches = new();
    private readonly Mailbox<TMessage> _mailbox;
    private readonly Func<IActor<TMessage>> _factory;
    private readonly SpawnOptions _options;
    private readonly ActorRuntime _runtime;
    private readonly ActorChildren _siblings;
    private readonly ActorChildren _children;
    private readonly RestartBudget _restarts;
    private readonly SavedState _state;
    private readonly CellContext<TMessage> _context;
    private IActor<TMessage> _actor;

    public MailboxActorCell(
        ActorPath path, Func<IActor<TMessage>> factory, SpawnOptions options, ActorRuntime runtime, ActorChildren siblings)
    {
        Path = path;
        _factory = factory;
        _options = options;
        _runtime = runtime;
        _siblings = siblings;
        _mailbox = new Mailbox<TMessage>(options.MailboxCapacity);
        _children = new ActorChildren(this, runtime);
        _restarts = new RestartBudget(runtime.Time);
        _actor = factory();
        _state = new SavedState(_actor, path, runtime);
        _context = new CellContext<TMessage>(this, _children, _watches, _state);
    }

    public ActorPath Path { get; }

    public TimeProvider Time => _runtime.Time;

    public CancellationToken Stopping => _mailbox.Stopping;

    public bool IsEnding => _mailbox.IsEnding;

    public Task Terminated => _terminated.Task;

    private TimeSpan? IdleTimeout
    {
        get
        {
            // One not found by key could not be started again.
            var limit = _siblings.AreFoundByKey ? _options.IdleTimeout ?? (_actor is IStateful ? DefaultIdleTimeout : null) : null;
            return limit == Timeout.InfiniteTimeSpan ? null : limit;
        }
    }

    public void Start(Task after)
    {
        PostSignal(new Signal.Started());
        // RunAsync catches everything and reports it through Terminated, so the task itself is not observed.
        _ = Task.Run(() => RunAsync(after));
    }

    public TellOutcome Tell(TMessage message) => Tell(message, null);

    public TellOutcome Tell(TMessage message, object? replyTo) => _mailbox.Tell(message, replyTo);

    public ValueTask<TellOutcome> TellAsync(TMessage message, CancellationToken cancellationToken) =>
        TellAsync(message, null, cancellationToken);

    public ValueTask<TellOutcome> TellAsync(TMessage message, object? replyTo, CancellationToken cancellationToken) =>
        _mailbox.TellAsync(new Envelope<TMessage>.Message(message) { ReplyTo = replyTo }, cancellationToken);

    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(timeout ?? _options.ReplyTimeout, Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var handled = new TaskCompletionSource<DeliveryOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var envelope = new Envelope<TMessage>.Message(message) { Handled = handled, Command = command };
            var told = await _mailbox.TellAsync(envelope, wait.Token).ConfigureAwait(false);
            return told is TellOutcome.Accepted
                ? await handled.Task.WaitAsync(wait.Token).ConfigureAwait(false)
                : new DeliveryOutcome.NotAccepted(told);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return new DeliveryOutcome.TimedOut();
        }
    }

    public ValueTask<AskOutcome<TReply>> Ask<TReply>(TMessage request, TimeSpan? timeout, CancellationToken cancellationToken) =>
        AskExchange.RunAsync<TMessage, TReply>(request, (reply, wait) => TellAsync(request, reply, wait), timeout ?? _options.ReplyTimeout, Time, cancellationToken);

    public TellOutcome Forward<TReply>(TMessage request, IReplyTo<TReply> replyTo) => Request.Forward(request, replyTo, Tell);

    public void RequestStop() => _mailbox.RequestStop();

    public void PostSignal(Signal signal) => _mailbox.Post(new Envelope<TMessage>.SystemSignal(signal));

    public void Supervise(Exception error) => _mailbox.Post(new Envelope<TMessage>.FailedOutside(error));

    public bool AddWatcher(IActorCell watcher) => _watches.AddWatcher(watcher);

    public void RemoveWatcher(IActorCell watcher) => _watches.RemoveWatcher(watcher);

    public Task<bool> ForgetSentAsync(CommandId command)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return _mailbox.Post(new Envelope<TMessage>.SentHandled(command, done)) ? done.Task : Task.FromResult(false);
    }

    public void FinishCommand(CommandId command) => _mailbox.Post(new Envelope<TMessage>.CommandFinished(command));

    private async Task RunAsync(Task after)
    {
        await after.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        Exception? failure = null;
        try
        {
            await _state.RestoreAsync(_actor).ConfigureAwait(false);
            await foreach (var envelope in _mailbox.ReadUntilStopAsync(IdleTimeout, Time, () => _context.IsFree).ConfigureAwait(false))
            {
                await HandleAsync(envelope).ConfigureAwait(false);
                if (_options.RestartsAfterEachMessage && envelope is Envelope<TMessage>.Message && _actor is IStateful && _context.IsFree && !IsEnding)
                {
                    await StartAgainAsync().ConfigureAwait(false);
                }
            }
        }
#pragma warning disable CA1031 // A failure of a supervision strategy, a factory or a load is reported through Terminated.
        catch (Exception error)
#pragma warning restore CA1031
        {
            failure = error;
            RequestStop();
        }

        // Does nothing unless the actor was idle, which ends the reading without a stop having been requested.
        RequestStop();
        try
        {
            await FinishAsync(save: failure is null).ConfigureAwait(false);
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
            if (_state.IsUnknown)
            {
                _runtime.Sends?.Recover(Path);
            }

            _runtime.Failed?.Invoke(Path, failure);
        }
    }

    /// <summary>Does to the actor what stopping for being idle and starting at the next message would.</summary>
    private async Task StartAgainAsync()
    {
        await HandleAsync(new Envelope<TMessage>.SystemSignal(new Signal.Stopping())).ConfigureAwait(false);
        _actor = _factory();
        await _state.RestoreAsync(_actor).ConfigureAwait(false);
        await HandleAsync(new Envelope<TMessage>.SystemSignal(new Signal.Started())).ConfigureAwait(false);
    }

    private async Task HandleAsync(Envelope<TMessage> envelope)
    {
        try
        {
            switch (envelope)
            {
                case Envelope<TMessage>.Message told:
                    if (!_state.HasHandled(told.Command))
                    {
                        _context.Asker = told.ReplyTo;
                        await _state.HandleAsync(_actor, () => _actor.Receive(told.Value, _context), told.Command).ConfigureAwait(false);
                    }

                    told.Handled?.SetResult(new DeliveryOutcome.Handled());
                    break;
                case Envelope<TMessage>.SystemSignal signal:
                    await _state.HandleAsync(_actor, () => _actor.OnSignal(signal.Signal, _context), null, isLast: signal.Signal is Signal.Stopping).ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.FailedOutside failed:
                    await SuperviseAsync(failed.Error).ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.SentHandled sent:
                    await _state.ForgetSentAsync(_actor, sent.Command).ConfigureAwait(false);
                    sent.Done.SetResult(true);
                    break;
                case Envelope<TMessage>.CommandFinished finished:
                    _state.FinishCommand(finished.Command);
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
            var message = envelope as Envelope<TMessage>.Message;
            message?.Handled?.SetResult(new DeliveryOutcome.Failed());
            (message?.ReplyTo as IReplyChannel)?.Refuse(WireAnswer.Failed);
            (envelope as Envelope<TMessage>.SentHandled)?.Done.SetResult(false);
            await SuperviseAsync(error).ConfigureAwait(false);
        }
    }

    private async Task SuperviseAsync(Exception error)
    {
        // Whatever the strategy decides, what the failed handler did to the state is undone.
        await _state.RestoreAsync(_actor).ConfigureAwait(false);
        switch (_options.Supervision(Path, error))
        {
            case SupervisorDirective.Resume:
                break;
            case SupervisorDirective.Restart restart when _restarts.TryTake(restart):
                await _children.StopAllAsync(close: false).ConfigureAwait(false);
                _actor = _factory();
                await _state.RestoreAsync(_actor).ConfigureAwait(false);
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

    private async Task FinishAsync(bool save)
    {
        await _children.StopAllAsync(close: true).ConfigureAwait(false);

        await _context.StopTimersAsync().ConfigureAwait(false);

        // After a failure the state may never have been loaded, so it is not saved over what the store holds.
        ValueTask Stop() => _actor.OnSignal(new Signal.Stopping(), _context);
        await (save ? _state.HandleAsync(_actor, Stop, null, isLast: true) : Stop().AsTask()).ConfigureAwait(false);
    }
}
