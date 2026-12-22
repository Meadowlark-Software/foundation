using NATS.Client.Core;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Carries messages between nodes over core NATS, on one subject per node, such as <c>actors.bank-1</c>.</summary>
/// <remarks>The caller owns the connection. Nothing is stored: a message to a node that is down is lost, or refused at once when requested.</remarks>
public sealed class NatsActorTransport : IActorTransport
{
    // The caller's token is the only limit, as a request may wait for a handler to finish.
    private static readonly NatsSubOpts NoTimeout = new() { Timeout = Timeout.InfiniteTimeSpan };

    private readonly INatsConnection _nats;
    private readonly string _prefix;

    /// <summary>Initializes a new instance of the <see cref="NatsActorTransport"/> class.</summary>
    /// <param name="nats">The connection.</param>
    /// <param name="prefix">What each node's subject starts with, so unrelated systems can share a server.</param>
    public NatsActorTransport(INatsConnection nats, string prefix = "actors")
    {
        _nats = nats;
        _prefix = prefix;
    }

    /// <inheritdoc/>
    public async ValueTask<IAsyncDisposable> ListenAsync(
        string node, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive, CancellationToken cancellationToken)
    {
        var subscription = await _nats.SubscribeCoreAsync<byte[]>(Subject(node), cancellationToken: cancellationToken).ConfigureAwait(false);

        // The server answers in order, so once it has answered this it knows of the subscription.
        await _nats.PingAsync(cancellationToken).ConfigureAwait(false);
        return new NatsListening(subscription, receive);
    }

    /// <inheritdoc/>
    public ValueTask SendAsync(string node, byte[] message) => _nats.PublishAsync(Subject(node), message);

    /// <inheritdoc/>
    public async ValueTask<byte[]?> RequestAsync(string node, byte[] message, CancellationToken cancellationToken)
    {
        try
        {
            var answer = await _nats.RequestAsync<byte[], byte[]>(
                Subject(node), message, replyOpts: NoTimeout, cancellationToken: cancellationToken).ConfigureAwait(false);
            return answer.Data;
        }
        catch (NatsNoRespondersException)
        {
            return null;
        }
    }

    private string Subject(string node) => $"{_prefix}.{node}";
}
