using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

namespace Meadowlark.Foundation.Actors;

/// <summary>An actor's queue: bounded for messages, and unbounded for the signals and stops that must never be refused.</summary>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "An address outlives its actor, and a late tell must not throw. Neither field holds an unmanaged resource: the semaphore's wait handle is never made, and the token source has no timer.")]
internal sealed class Mailbox<TMessage>
{
    private readonly Channel<Envelope<TMessage>> _queue =
        Channel.CreateUnbounded<Envelope<TMessage>>(new UnboundedChannelOptions { SingleReader = true });

    private readonly CancellationTokenSource _stopping = new();
    private readonly SemaphoreSlim _room;
    private readonly Lock _gate = new();
    private bool _retired;

    public Mailbox(int capacity)
    {
        _room = new SemaphoreSlim(capacity);
    }

    /// <summary>Gets how many messages were dropped that nobody waits to hear of.</summary>
    public int Lost { get; private set; }

    public CancellationToken Stopping => _stopping.Token;

    /// <summary>Gets a value indicating whether nothing more is taken, though the actor may still be finishing.</summary>
    public bool IsEnding => IsRetired || _stopping.IsCancellationRequested;

    /// <summary>Gets a value indicating whether the actor stopped for being idle, so that whatever is refused was never queued.</summary>
    public bool IsRetired => Volatile.Read(ref _retired);

    /// <summary>Gets a value indicating whether something is waiting to be read now.</summary>
    public bool IsAnyWaiting => _queue.Reader.TryPeek(out _);

    public TellOutcome Tell(TMessage message, object? replyTo)
    {
        if (_stopping.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        return _room.Wait(0) ? Enqueue(new Envelope<TMessage>.Message(message) { ReplyTo = replyTo }) : TellOutcomes.MailboxFull;
    }

    public async ValueTask<TellOutcome> TellAsync(
        Envelope<TMessage>.Message message, CancellationToken cancellationToken)
    {
        if (_stopping.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        using var wait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _stopping.Token);
        try
        {
            await _room.WaitAsync(wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        return Enqueue(message);
    }

    /// <returns>Whether it was queued, which it is not once the actor has stopped.</returns>
    public bool Post(Envelope<TMessage> envelope)
    {
        // With the gate, a message is either queued before the actor is found idle, or refused.
        lock (_gate)
        {
            return _queue.Writer.TryWrite(envelope);
        }
    }

    /// <summary>Refuses new messages, and has the reader drop those queued.</summary>
    public void RequestStop()
    {
        if (!_stopping.IsCancellationRequested)
        {
            _stopping.Cancel();
            Post(new Envelope<TMessage>.StopRequested());
        }
    }

    /// <summary>Reads what arrives, dropping messages once stopping, until a stop is requested or the actor is idle.</summary>
    /// <param name="idleness">How long nothing must arrive for the actor to be idle, or <see langword="null"/> for never.</param>
    /// <param name="time">The clock.</param>
    /// <param name="mayRetire">Whether an idle actor has nothing else to stay for.</param>
    public async IAsyncEnumerable<Envelope<TMessage>> ReadUntilStopAsync(TimeSpan? idleness, TimeProvider time, Func<bool> mayRetire)
    {
        while (true)
        {
            if (!_queue.Reader.TryRead(out var envelope))
            {
                if (!await WaitAsync(idleness, time, mayRetire).ConfigureAwait(false))
                {
                    yield break;
                }

                continue;
            }

            if (envelope is Envelope<TMessage>.StopRequested)
            {
                yield break;
            }

            if (envelope is Envelope<TMessage>.Message)
            {
                _room.Release();
            }

            if (_stopping.IsCancellationRequested)
            {
                Drop(envelope);
            }
            else
            {
                yield return envelope;
            }
        }
    }

    /// <summary>Drops what is left, telling the senders that wait.</summary>
    public void Close()
    {
        _stopping.Cancel();
        _queue.Writer.TryComplete();
        while (_queue.Reader.TryRead(out var envelope))
        {
            Drop(envelope);
        }
    }

    private void Drop(Envelope<TMessage> envelope)
    {
        var message = envelope as Envelope<TMessage>.Message ?? (envelope as Envelope<TMessage>.FromFollower)?.Question;
        if (message is { Handled: null, ReplyTo: null })
        {
            Lost++;
        }

        message?.Handled?.SetResult(new DeliveryOutcome.NotAccepted(TellOutcomes.Stopped));
        (message?.ReplyTo as IReplyChannel)?.Refuse(WireAnswer.Stopped);
        (envelope as Envelope<TMessage>.SentHandled)?.Done.SetResult(false);
        (envelope as Envelope<TMessage>.LateReply)?.Done.SetResult(false);
        (envelope as Envelope<TMessage>.ReminderDue)?.Done.SetResult(false);
        (envelope as Envelope<TMessage>.SetAsideSettled)?.Done.SetResult(false);
    }

    /// <returns>Whether there is more to read.</returns>
    private async Task<bool> WaitAsync(TimeSpan? idleness, TimeProvider time, Func<bool> mayRetire)
    {
        var arrival = _queue.Reader.WaitToReadAsync().AsTask();
        while (idleness is { } limit && !arrival.IsCompleted)
        {
            await ((Task)arrival).WaitAsync(limit, time).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (!arrival.IsCompleted && mayRetire() && TryRetire())
            {
                return false;
            }
        }

        return await arrival.ConfigureAwait(false);
    }

    private bool TryRetire()
    {
        lock (_gate)
        {
            if (_queue.Reader.TryPeek(out _))
            {
                return false;
            }

            Volatile.Write(ref _retired, true);
            _queue.Writer.TryComplete();
            return true;
        }
    }

    private TellOutcome Enqueue(Envelope<TMessage>.Message message)
    {
        if (Post(message))
        {
            return TellOutcomes.Accepted;
        }

        _room.Release();
        return TellOutcomes.Stopped;
    }
}
