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

    public Mailbox(int capacity)
    {
        _room = new SemaphoreSlim(capacity);
    }

    public CancellationToken Stopping => _stopping.Token;

    public TellOutcome Tell(TMessage message)
    {
        if (_stopping.IsCancellationRequested)
        {
            return TellOutcomes.Stopped;
        }

        return _room.Wait(0) ? Enqueue(new Envelope<TMessage>.Message(message, null, null)) : TellOutcomes.MailboxFull;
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
    public bool Post(Envelope<TMessage> envelope) => _queue.Writer.TryWrite(envelope);

    /// <summary>Refuses new messages, and has the reader drop those queued.</summary>
    public void RequestStop()
    {
        if (!_stopping.IsCancellationRequested)
        {
            _stopping.Cancel();
            Post(new Envelope<TMessage>.StopRequested());
        }
    }

    /// <summary>Reads what arrives, dropping messages once stopping, until a stop is requested.</summary>
    public async IAsyncEnumerable<Envelope<TMessage>> ReadUntilStopAsync()
    {
        await foreach (var envelope in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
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

    private static void Drop(Envelope<TMessage> envelope)
    {
        (envelope as Envelope<TMessage>.Message)?.Handled?.SetResult(new DeliveryOutcome.NotAccepted(TellOutcomes.Stopped));
        (envelope as Envelope<TMessage>.SentHandled)?.Done.SetResult(false);
    }

    private TellOutcome Enqueue(Envelope<TMessage>.Message message)
    {
        if (_queue.Writer.TryWrite(message))
        {
            return TellOutcomes.Accepted;
        }

        _room.Release();
        return TellOutcomes.Stopped;
    }
}
