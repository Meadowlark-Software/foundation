using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>Has one actor handle its mailbox, one envelope at a time, saves what that did, and supervises it.</summary>
/// <remarks>
/// While more is waiting, it goes on before it saves, so that one save does for all of them. Until then nobody is told of any.
/// If the save fails, all of them have; if a handler does, those before it are saved without it.
/// </remarks>
internal sealed class ActorLoop<TMessage>
{
    // Short beside a save, so that nobody waits much longer for a reply than if each message was saved by itself.
    private static readonly TimeSpan LongestUnsaved = TimeSpan.FromMilliseconds(5);

    private readonly ActorInstance<TMessage> _actor;
    private readonly Mailbox<TMessage> _mailbox;
    private readonly CellContext<TMessage> _context;
    private readonly SpawnOptions _options;
    private readonly ActorChildren _children;
    private readonly ActorChildren _siblings;
    private readonly TimeProvider _time;
    private readonly RestartBudget _restarts;
    private long _savedAt;

    public ActorLoop(
        ActorInstance<TMessage> actor, Mailbox<TMessage> mailbox, CellContext<TMessage> context, SpawnOptions options, (ActorChildren Children, ActorChildren Siblings) family, TimeProvider time)
    {
        _actor = actor;
        _mailbox = mailbox;
        _context = context;
        _options = options;
        (_children, _siblings) = family;
        _time = time;
        _restarts = new RestartBudget(time);
    }

    private SavedState State => _actor.State;

    /// <summary>Runs the actor until it is to stop, and stops it.</summary>
    /// <param name="idleTimeout">How long it may have nothing to do.</param>
    /// <returns>What its supervision could not deal with, if anything.</returns>
    public async Task<Exception?> RunAsync(TimeSpan? idleTimeout)
    {
        Exception? failure = null;
        try
        {
            await _actor.RestoreAsync().ConfigureAwait(false);
            await foreach (var envelope in _mailbox.ReadUntilStopAsync(idleTimeout, _time, () => _context.IsFree).ConfigureAwait(false))
            {
                await HandleAsync(envelope).ConfigureAwait(false);
                if (envelope is Envelope<TMessage>.SystemSignal { Signal: Signal.Started })
                {
                    await _actor.RetrySetAsideAsync(_context).ConfigureAwait(false);
                }

                if (_options.RestartsAfterEachMessage && IsHandledByTheActor(envelope) && _actor.IsStateful && _context.IsFree && !_mailbox.IsEnding)
                {
                    await StartAgainAsync().ConfigureAwait(false);
                }
            }

            await SettleAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A failure of a supervision strategy, a factory or a load is reported as what it returns.
        catch (Exception error)
#pragma warning restore CA1031
        {
            failure = error;
            State.Abandon();
        }

        // The actor may have been idle, which ends the reading without a stop having been requested.
        _mailbox.RequestStop();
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

        return failure;
    }

    private static bool IsHandledByTheActor(Envelope<TMessage> envelope) =>
        envelope is Envelope<TMessage>.Message or Envelope<TMessage>.LateReply or Envelope<TMessage>.ReminderDue or Envelope<TMessage>.SentHandled { Answer.Reply: not null };

    /// <summary>Does to the actor what stopping for being idle and starting at the next message would.</summary>
    private async Task StartAgainAsync()
    {
        await HandleAsync(new Envelope<TMessage>.SystemSignal(new Signal.Stopping())).ConfigureAwait(false);
        await _actor.ReplaceAsync().ConfigureAwait(false);
        await HandleAsync(new Envelope<TMessage>.SystemSignal(new Signal.Started())).ConfigureAwait(false);
    }

    private async Task HandleAsync(Envelope<TMessage> envelope)
    {
        // The others do not go together with what is not saved, such as a signal that has the actor start others.
        var isJoined = IsHandledByTheActor(envelope) || envelope is Envelope<TMessage>.SentHandled or Envelope<TMessage>.CommandFinished;
        if (!isJoined)
        {
            await SettleAsync().ConfigureAwait(false);
        }

        if (!State.IsUnsaved)
        {
            _savedAt = _time.GetTimestamp();
        }

        using var span = ActorTracing.Handle(_actor.Path, envelope);
        try
        {
            var done = await ReceiveAsync(envelope).ConfigureAwait(false);
            if (isJoined && MayGoOn())
            {
                State.WhenSaved(done, failed: () => Fail(envelope, new DeliveryOutcome.Failed()));
            }
            else
            {
                await State.CommitAsync().ConfigureAwait(false);
                done();
            }
        }
#pragma warning disable CA1031 // Whatever a handler throws is the supervision strategy's to judge.
        catch (Exception error)
#pragma warning restore CA1031
        {
            span?.SetStatus(ActivityStatusCode.Error, error.Message);
            await FailAsync(envelope, error).ConfigureAwait(false);
        }
    }

    /// <summary>Tells whether the next message can be handled before this one is saved.</summary>
    private bool MayGoOn() =>
        _actor.IsStateful && !_options.RestartsAfterEachMessage && !State.DidWait && !_mailbox.IsEnding && _mailbox.IsAnyWaiting && _time.GetElapsedTime(_savedAt) < LongestUnsaved;

    /// <returns>What tells who waits for it, once it is saved.</returns>
    private async Task<Action> ReceiveAsync(Envelope<TMessage> envelope)
    {
        switch (envelope)
        {
            case Envelope<TMessage>.Message told:
                var isHandled = await _actor.ReceiveAsync(told, _context).ConfigureAwait(false);
                return () => told.Handled?.SetResult(isHandled ? new DeliveryOutcome.Handled() : new DeliveryOutcome.TimedOut());
            case Envelope<TMessage>.SystemSignal signal:
                await _actor.SignalAsync(signal.Signal, _context).ConfigureAwait(false);
                break;
            case Envelope<TMessage>.FailedOutside failed:
                _options.Failing?.Invoke(_actor.Path, null, failed.Error);
                await SuperviseAsync(failed.Error).ConfigureAwait(false);
                break;
            case Envelope<TMessage>.SentHandled sent:
                await _actor.ForgetSentAsync(sent.Command, sent.Answer, _context).ConfigureAwait(false);
                return () => sent.Done.SetResult(true);
            case Envelope<TMessage>.LateReply reply:
                await _actor.ReceiveLateReplyAsync(reply, _context).ConfigureAwait(false);
                return () => reply.Done.SetResult(true);
            case Envelope<TMessage>.ReminderDue due:
                await _actor.RemindAsync(due.Command, _context).ConfigureAwait(false);
                return () => due.Done.SetResult(true);
            case Envelope<TMessage>.SetAsideSettled settled:
                var isRid = settled.IsRetry
                    ? await _actor.RetrySetAsideAsync(_context, settled.Command).ConfigureAwait(false)
                    : await _actor.DropSetAsideAsync(settled.Command).ConfigureAwait(false);
                return () => settled.Done.SetResult(isRid);
            case Envelope<TMessage>.CommandFinished finished:
                State.FinishCommand(finished.Command, finished.Wait);
                break;
            case Envelope<TMessage>.FoundMarked:
                // The node that had it before may have crashed after it saved something that this one has not read.
                await State.TakeMarkAsync().ConfigureAwait(false);
                await _actor.ReadAgainAsync().ConfigureAwait(false);
                break;
            case Envelope<TMessage>.SavedElsewhere:
                await _actor.ReadAgainAsync().ConfigureAwait(false);
                break;
            case Envelope<TMessage>.StopRequested:
                break;
        }

        return static () => { };
    }

    /// <summary>Saves what was handled, if that was put off.</summary>
    private async Task SettleAsync()
    {
        try
        {
            await State.CommitAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // As for a handler's failure.
        catch (Exception error)
#pragma warning restore CA1031
        {
            await SuperviseAsync(error).ConfigureAwait(false);
        }
    }

    private async Task FailAsync(Envelope<TMessage> envelope, Exception error)
    {
        // Those before it are not to fail with it. If it was their save that failed, there are none any more.
        await SettleAsync().ConfigureAwait(false);

        // Told first, so a sender learns of the failure even if supervising it fails.
        var message = envelope as Envelope<TMessage>.Message;
        var command = envelope switch
        {
            Envelope<TMessage>.SentHandled sent => sent.Command,
            Envelope<TMessage>.LateReply late => late.Command,
            Envelope<TMessage>.ReminderDue due => due.Command,
            _ => message?.Delivery?.Command,
        };
        var isToBlame = _options.Failing?.Invoke(_actor.Path, command, error) ?? true;
        var isSetAside = isToBlame && await _actor.TrySetAsideAsync(message?.Delivery, error).ConfigureAwait(false);
        Fail(envelope, isSetAside ? new DeliveryOutcome.Handled() : new DeliveryOutcome.Failed());
        await SuperviseAsync(error).ConfigureAwait(false);
    }

    private static void Fail(Envelope<TMessage> envelope, DeliveryOutcome outcome)
    {
        switch (envelope)
        {
            case Envelope<TMessage>.Message message:
                message.Handled?.SetResult(outcome);
                (message.ReplyTo as IReplyChannel)?.Refuse(WireAnswer.Failed);
                break;
            case Envelope<TMessage>.SentHandled sent:
                sent.Done.SetResult(false);
                break;
            case Envelope<TMessage>.LateReply late:
                late.Done.SetResult(false);
                break;
            case Envelope<TMessage>.ReminderDue due:
                due.Done.SetResult(false);
                break;
            case Envelope<TMessage>.SetAsideSettled settled:
                settled.Done.SetResult(false);
                break;
        }
    }

    private async Task SuperviseAsync(Exception error)
    {
        // Whatever the strategy decides, what the failed handler did to the state is undone.
        await _actor.RestoreAsync().ConfigureAwait(false);
        switch (_options.Supervision(_actor.Path, error))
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
                _mailbox.RequestStop();
                break;
            case SupervisorDirective.Escalate:
                _mailbox.RequestStop();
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
        await State.CommitAsync().ConfigureAwait(false);
    }
}
