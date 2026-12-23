using System.Collections.Concurrent;
using NATS.Client.Core;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>One node's subscription, and the messages it is still answering.</summary>
internal sealed class NatsListening : IAsyncDisposable
{
    private readonly ConcurrentDictionary<Task, bool> _answering = new();
    private readonly INatsSub<byte[]> _subscription;
    private readonly Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> _receive;
    private readonly Task _reading;

    public NatsListening(INatsSub<byte[]> subscription, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive)
    {
        _subscription = subscription;
        _receive = receive;
        _reading = Task.Run(ReadAsync);
    }

    /// <summary>Takes no more messages, and lets those taken be answered.</summary>
    public async ValueTask DisposeAsync()
    {
        await _subscription.UnsubscribeAsync().ConfigureAwait(false);
        await _reading.ConfigureAwait(false);
        await Task.WhenAll(_answering.Keys).ConfigureAwait(false);
        await _subscription.DisposeAsync().ConfigureAwait(false);
    }

    private async Task ReadAsync()
    {
        await foreach (var message in _subscription.Msgs.ReadAllAsync().ConfigureAwait(false))
        {
            // Not awaited, so a full mailbox holds up only its own senders; it still starts in order.
            var answering = AnswerAsync(message);
            if (!answering.IsCompleted)
            {
                _answering[answering] = true;
                _ = answering.ContinueWith(done => _answering.TryRemove(done, out _), TaskScheduler.Default);
            }
        }
    }

    private async Task AnswerAsync(NatsMsg<byte[]> message)
    {
        try
        {
            var answer = await _receive(message.Data ?? []).ConfigureAwait(false);
            if (message.ReplyTo is not null)
            {
                await message.ReplyAsync(answer).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is NatsException or ObjectDisposedException or OperationCanceledException)
        {
            // An answer that cannot be sent is one its sender will time out on.
        }
    }
}
