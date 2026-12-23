using System.Diagnostics;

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
    private readonly ActorInstance<TMessage> _actor;
    private readonly Mailbox<TMessage> _mailbox;
    private readonly SpawnOptions _options;
    private readonly ActorRuntime _runtime;
    private readonly ActorChildren _siblings;
    private readonly ActorChildren _children;
    private readonly RestartBudget _restarts;
    private readonly CellContext<TMessage> _context;

    public MailboxActorCell(ActorInstance<TMessage> actor, SpawnOptions options, ActorRuntime runtime, ActorChildren siblings)
    {
        _actor = actor;
        _options = options;
        _runtime = runtime;
        _siblings = siblings;
        _mailbox = new Mailbox<TMessage>(options.MailboxCapacity);
        _children = new ActorChildren(this, runtime);
        _restarts = new RestartBudget(runtime.Time);
        _context = new CellContext<TMessage>(this, _children, _watches, (actor.State, actor.Askers));
    }

    public ActorPath Path => _actor.Path;

    public TimeProvider Time => _runtime.Time;

    public CancellationToken Stopping => _mailbox.Stopping;

    public bool IsEnding => _mailbox.IsEnding;

    public Task Terminated => _terminated.Task;

    private TimeSpan? IdleTimeout
    {
        get
        {
            // One not found by key could not be started again.
            var limit = _siblings.AreFoundByKey ? _options.IdleTimeout ?? (_actor.IsStateful ? DefaultIdleTimeout : null) : null;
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

    public ValueTask<DeliveryOutcome> DeliverAsync(TMessage message, TimeSpan? timeout, CommandId? command, CancellationToken cancellationToken) =>
        DeliverAsync(message, timeout, new Delivery(command), cancellationToken);

    public async ValueTask<DeliveryOutcome> DeliverAsync(
        TMessage message, TimeSpan? timeout, Delivery delivery, CancellationToken cancellationToken)
    {
        using var deadline = new CancellationTokenSource(timeout ?? _options.ReplyTimeout, Time);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var handled = new TaskCompletionSource<DeliveryOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            var envelope = new Envelope<TMessage>.Message(message) { Handled = handled, Delivery = delivery };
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

    /// <returns>Whether it was queued, which it is not once the actor has stopped.</returns>
    public bool Post(Envelope<TMessage> envelope) => _mailbox.Post(envelope);

    private async Task RunAsync(Task after)
    {
        // The message that started the actor is one of many, each with a span of its own.
        Activity.Current = null;
        await after.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        Exception? failure = null;
        try
        {
            await _actor.RestoreAsync().ConfigureAwait(false);
            await foreach (var envelope in _mailbox.ReadUntilStopAsync(IdleTimeout, Time, () => _context.IsFree).ConfigureAwait(false))
            {
                await HandleAsync(envelope).ConfigureAwait(false);
                if (envelope is Envelope<TMessage>.SystemSignal { Signal: Signal.Started })
                {
                    await _actor.RetrySetAsideAsync(_context).ConfigureAwait(false);
                }

                if (_options.RestartsAfterEachMessage && envelope is Envelope<TMessage>.Message or Envelope<TMessage>.SentHandled { Answer.Reply: not null } or Envelope<TMessage>.LateReply && _actor.IsStateful && _context.IsFree && !IsEnding)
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
            if (_actor.State.IsUnknown)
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
        await _actor.ReplaceAsync().ConfigureAwait(false);
        await HandleAsync(new Envelope<TMessage>.SystemSignal(new Signal.Started())).ConfigureAwait(false);
    }

    private async Task HandleAsync(Envelope<TMessage> envelope)
    {
        using var span = ActorTracing.Handle(Path, envelope);
        try
        {
            switch (envelope)
            {
                case Envelope<TMessage>.Message told:
                    var isHandled = await _actor.ReceiveAsync(told, _context).ConfigureAwait(false);
                    told.Handled?.SetResult(isHandled ? new DeliveryOutcome.Handled() : new DeliveryOutcome.TimedOut());
                    break;
                case Envelope<TMessage>.SystemSignal signal:
                    await _actor.SignalAsync(signal.Signal, _context).ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.FailedOutside failed:
                    _options.Failing?.Invoke(Path, null, failed.Error);
                    await SuperviseAsync(failed.Error).ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.SentHandled sent:
                    await _actor.ForgetSentAsync(sent.Command, sent.Answer, _context).ConfigureAwait(false);
                    sent.Done.SetResult(true);
                    break;
                case Envelope<TMessage>.LateReply reply:
                    await _actor.ReceiveLateReplyAsync(reply, _context).ConfigureAwait(false);
                    reply.Done.SetResult(true);
                    break;
                case Envelope<TMessage>.SetAsideSettled settled:
                    settled.Done.SetResult(settled.IsRetry
                        ? await _actor.RetrySetAsideAsync(_context, settled.Command).ConfigureAwait(false)
                        : await _actor.DropSetAsideAsync(settled.Command).ConfigureAwait(false));
                    break;
                case Envelope<TMessage>.CommandFinished finished:
                    _actor.State.FinishCommand(finished.Command, finished.Wait);
                    break;
                case Envelope<TMessage>.FoundMarked:
                    await _actor.State.TakeMarkAsync().ConfigureAwait(false);
                    break;
                case Envelope<TMessage>.StopRequested:
                    break;
            }
        }
#pragma warning disable CA1031 // Whatever a handler throws is the supervision strategy's to judge.
        catch (Exception error)
#pragma warning restore CA1031
        {
            span?.SetStatus(ActivityStatusCode.Error, error.Message);

            // Told first, so a sender learns of the failure even if supervising it fails.
            var message = envelope as Envelope<TMessage>.Message;
            var sent = envelope as Envelope<TMessage>.SentHandled;
            var late = envelope as Envelope<TMessage>.LateReply;
            var isToBlame = _options.Failing?.Invoke(Path, sent?.Command ?? late?.Command ?? message?.Delivery?.Command, error) ?? true;
            message?.Handled?.SetResult(isToBlame && await _actor.TrySetAsideAsync(message.Delivery, error).ConfigureAwait(false) ? new DeliveryOutcome.Handled() : new DeliveryOutcome.Failed());
            (message?.ReplyTo as IReplyChannel)?.Refuse(WireAnswer.Failed);
            sent?.Done.SetResult(false);
            late?.Done.SetResult(false);
            (envelope as Envelope<TMessage>.SetAsideSettled)?.Done.SetResult(false);
            await SuperviseAsync(error).ConfigureAwait(false);
        }
    }

    private async Task SuperviseAsync(Exception error)
    {
        // Whatever the strategy decides, what the failed handler did to the state is undone.
        await _actor.RestoreAsync().ConfigureAwait(false);
        switch (_options.Supervision(Path, error))
        {
            case SupervisorDirective.Resume:
                break;
            case SupervisorDirective.Restart restart when _restarts.TryTake(restart):
                await _children.StopAllAsync(close: false).ConfigureAwait(false);
                await _actor.ReplaceAsync().ConfigureAwait(false);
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
        await _actor.SignalAsync(new Signal.Stopping(), _context, save).ConfigureAwait(false);
    }
}
