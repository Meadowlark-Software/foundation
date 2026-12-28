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

    private static readonly SupervisorDirective RestartAlways = new SupervisorDirective.Restart(MaxRestarts: int.MaxValue, Within: TimeSpan.Zero);

    // One that fails each time it starts would otherwise do so for good.
    private static readonly SupervisorDirective RestartSome = new SupervisorDirective.Restart(MaxRestarts: 3, Within: TimeSpan.FromMinutes(1));

    private readonly ActorInstance<TMessage> _actor;
    private readonly Mailbox<TMessage> _mailbox;
    private readonly CellContext<TMessage> _context;
    private readonly SpawnOptions _options;
    private readonly ActorChildren _children;
    private readonly ActorChildren _siblings;
    private readonly TimeProvider _time;
    private readonly FailureReport _failures;
    private readonly RestartBudget _restarts;
    private readonly Followers<TMessage> _followers;

    // For one that keeps no state, as any of it may have changed it.
    private long _handled;
    private long _savedAt;

    public ActorLoop(
        ActorInstance<TMessage> actor, Mailbox<TMessage> mailbox, CellContext<TMessage> context, SpawnOptions options, (ActorChildren Children, ActorChildren Siblings) family, ActorRuntime runtime)
    {
        _actor = actor;
        _mailbox = mailbox;
        _context = context;
        _options = options;
        (_children, _siblings) = family;
        _time = runtime.Time;
        _failures = runtime.Failures;
        _restarts = new RestartBudget(_time);
        _followers = new Followers<TMessage>(mailbox, _time);
    }

    /// <summary>Gets the failure that supervision stopped the actor for, if one did.</summary>
    public Exception? StoppedFor { get; private set; }

    private SavedState State => _actor.State;

    private long Changes => _actor.IsStateful ? State.Changes : _handled;

    /// <summary>Runs the actor until it is to stop, and stops it.</summary>
    /// <param name="idleTimeout">How long it may have nothing to do.</param>
    /// <returns>What its supervision could not deal with, if anything, which is told by then.</returns>
    public async Task<Exception?> RunAsync(TimeSpan? idleTimeout)
    {
        Exception? failure = null;
        try
        {
            await _actor.RestoreAsync().ConfigureAwait(false);
            await foreach (var envelope in _mailbox.ReadUntilStopAsync(idleTimeout, _time, () => _context.IsFree && !_followers.IsAny).ConfigureAwait(false))
            {
                await HandleAsync(envelope).ConfigureAwait(false);
                _followers.Tell(Changes);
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

            // Before anything that has a sender hear that the actor stops, as the lines below do.
            _failures.Tell(_actor.Path, error);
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
            if (failure is null)
            {
                failure = error;
                _failures.Tell(_actor.Path, error);
            }
        }

        _followers.Refuse();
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

    private async Task HandleAsync(Envelope<TMessage> next)
    {
        if (next is Envelope<TMessage>.SameReply same)
        {
            _followers.Keep(same, Changes);

            // Those before it may have put off their save for it, and nothing else may come.
            if (!MayGoOn())
            {
                await SettleAsync().ConfigureAwait(false);
            }

            return;
        }

        var envelope = next is Envelope<TMessage>.AskedAgain again ? again.Question : next;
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

        if (!Followers<TMessage>.IsOne(envelope))
        {
            _handled++;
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
                _followers.Begin(told, Changes);
                var isHandled = await _actor.ReceiveAsync(told, _context).ConfigureAwait(false);
                return () =>
                {
                    (told.ReplyTo as IReplyChannel)?.EndHandler();
                    told.Handled?.SetResult(isHandled ? new DeliveryOutcome.Handled() : new DeliveryOutcome.TimedOut());
                };
            case Envelope<TMessage>.SystemSignal signal:
                await _actor.SignalAsync(signal.Signal, _context).ConfigureAwait(false);
                break;
            case Envelope<TMessage>.FailedOutside failed:
                await SuperviseAsync(failed.Error, Blame(null, failed.Error)).ConfigureAwait(false);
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
            case Envelope<TMessage>.FromFollower or Envelope<TMessage>.StopRequested:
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
            await SuperviseAsync(error, Blame(null, error)).ConfigureAwait(false);
        }
    }

    /// <summary>Tells of a failure, before anyone who waits is.</summary>
    /// <returns>Whether it is the actor's own, and not what a test did to it.</returns>
    private bool Blame(CommandId? command, Exception error, GivenEvent? given = null)
    {
        if (_options.Failing is { } failing)
        {
            return failing(_actor.Path, command, error);
        }

        _failures.Tell(_actor.Path, given is null || command is null ? error : new EventFailedException(
            $"'{_actor.Path}' failed to handle event {command.Number} of '{command.Source.Split('@')[0]}', about '{given.About}', and is given it again until it does. {error.Message}", error));
        return true;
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
        var isToBlame = Blame(command, error, message?.Delivery?.Event);
        var isSetAside = isToBlame && await _actor.TrySetAsideAsync(message?.Delivery, error).ConfigureAwait(false);
        Fail(envelope, isSetAside ? new DeliveryOutcome.Handled() : new DeliveryOutcome.Failed());
        await SuperviseAsync(error, isToBlame, isStarting: envelope is Envelope<TMessage>.SystemSignal { Signal: Signal.Started or Signal.Restarted }).ConfigureAwait(false);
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

    private async Task SuperviseAsync(Exception error, bool isToBlame, bool isStarting = false)
    {
        // Whatever the strategy decides, what the failed handler did to the state is undone.
        await _actor.RestoreAsync().ConfigureAwait(false);
        switch (isToBlame ? _options.Supervision?.Invoke(_actor.Path, error) ?? (isStarting ? RestartSome : RestartAlways) : new SupervisorDirective.Resume())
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
                StoppedFor = error;
                _mailbox.RequestStop();
                break;
            case SupervisorDirective.Escalate:
                StoppedFor = error;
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
