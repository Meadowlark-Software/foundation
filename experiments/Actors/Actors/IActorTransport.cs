namespace Meadowlark.Foundation.Actors;

/// <summary>Carries bytes between nodes. It need not be durable: actors treat a lost message as a timeout.</summary>
public interface IActorTransport
{
    /// <summary>Starts receiving what is sent to a node, and returns once others can reach it.</summary>
    /// <param name="node">The node's name.</param>
    /// <param name="receive">
    /// Handles one message, returning the answer to a request. It is called in the order messages arrive, without
    /// waiting for the last call to complete.
    /// </param>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>What to dispose to stop receiving.</returns>
    ValueTask<IAsyncDisposable> ListenAsync(
        string node, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive, CancellationToken cancellationToken);

    /// <summary>Sends a message, in order with others to the same node, and does not wait for it to arrive.</summary>
    /// <param name="node">The node to send to.</param>
    /// <param name="message">The message.</param>
    /// <returns>A task that completes when the message is on its way.</returns>
    ValueTask SendAsync(string node, byte[] message);

    /// <summary>Sends a message and waits for the answer.</summary>
    /// <param name="node">The node to send to.</param>
    /// <param name="message">The message.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>The answer, or <see langword="null"/> when no such node is listening.</returns>
    ValueTask<byte[]?> RequestAsync(string node, byte[] message, CancellationToken cancellationToken);
}
