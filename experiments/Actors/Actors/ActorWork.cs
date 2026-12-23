namespace Meadowlark.Foundation.Actors;

/// <summary>The work one actor has given to run beside it, which tells it the result as a message, or replies with it.</summary>
internal sealed class ActorWork<TMessage>
{
    private readonly Lock _gate = new();
    private readonly MailboxActorCell<TMessage> _cell;
    private int _running;

    public ActorWork(MailboxActorCell<TMessage> cell)
    {
        _cell = cell;
    }

    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return _running == 0;
            }
        }
    }

    public void Run<TResult>(Func<CancellationToken, Task<TResult>> work, Func<TResult, TMessage> done, Func<Exception, TMessage>? failed = null) =>
        HeldReplies.Send(() => Start(() => WorkAsync(work, done, failed)));

    public void Run<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work)
    {
        if (replyTo is ISavedReplyTo)
        {
            throw new InvalidOperationException(
                "A request that came by Send cannot be replied to by work beside the actor, which a crash would lose; await the work in the handler instead, or take an Asker and keep it in the state.");
        }

        HeldReplies.Send(() =>
        {
            // Only now is the reply the work's to give: had the handler failed before, there would be no work.
            var channel = replyTo is ReplyChannel<TReply> asked ? asked.HandOver() : replyTo;
            Start(() => ReplyAsync(channel, work));
        },
        dropped: () => (replyTo as IReplyChannel)?.Refuse(WireAnswer.Failed));
    }

    /// <param name="work">Tells the actor of any failure, so its task is not observed.</param>
    private void Start(Func<Task> work)
    {
        lock (_gate)
        {
            _running++;
        }

        _ = Task.Run(async () =>
        {
            await work().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

            // After the actor was told, so it is not taken for idle in between.
            lock (_gate)
            {
                _running--;
            }
        });
    }

    private async Task ReplyAsync<TReply>(IReplyTo<TReply> replyTo, Func<CancellationToken, Task<TReply>> work)
    {
        try
        {
            replyTo.Reply(await work(_cell.Stopping).ConfigureAwait(false));
        }
#pragma warning disable CA1031 // Whatever the work throws is the actor's to deal with, once the asker knows.
        catch (Exception error)
#pragma warning restore CA1031
        {
            // Supervised first, so what the asker sends once it knows is handled after that.
            if (error is not OperationCanceledException || !_cell.Stopping.IsCancellationRequested)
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
            await _cell.TellAsync(done(await work(_cell.Stopping).ConfigureAwait(false)), _cell.Stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_cell.Stopping.IsCancellationRequested)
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
            await _cell.TellAsync(failed(error), _cell.Stopping).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_cell.Stopping.IsCancellationRequested)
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
