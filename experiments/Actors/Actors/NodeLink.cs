using System.Diagnostics.Metrics;

namespace Meadowlark.Foundation.Actors;

/// <summary>A node's way to the others: sends that nobody waits for, counted when lost, and requests.</summary>
internal sealed class NodeLink : IDisposable
{
    private readonly IActorTransport _transport;
    private readonly Meter _meter = new("Meadowlark.Foundation.Actors");
    private readonly Counter<long> _dropped;
    private readonly Counter<long> _retried;

    public NodeLink(ActorNodeOptions options, IActorTransport transport, TimeProvider time)
    {
        Options = options;
        Time = time;
        _transport = transport;
        Failures = new FailureReport(options.ActorFailed);
        _dropped = _meter.CreateCounter<long>("actors.messages.dropped", description: "Messages no sender was told were lost.");
        _retried = _meter.CreateCounter<long>("actors.sends.retried", description: "Attempts to deliver a saved message that must be repeated.");
    }

    public ActorNodeOptions Options { get; }

    public TimeProvider Time { get; }

    public FailureReport Failures { get; }

    /// <summary>Gets or sets a value indicating whether the node has joined the others, before which none is known.</summary>
    public bool IsStarted { get; set; }

    /// <summary>Gets or sets a value indicating whether the node stops, after which it reaches nobody.</summary>
    public bool IsEnded { get; set; }

    /// <summary>Gets or sets what receives the node's own messages, which need no transport.</summary>
    public Func<ReadOnlyMemory<byte>, ValueTask<byte[]>>? Own { get; set; }

    public void Send(string node, byte[] message) => _ = SendAsync(node, message);

    public async ValueTask<byte[]?> RequestAsync(string node, byte[] message, CancellationToken cancellationToken) => node == Options.Name && Own is not null
        ? await Own(message).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false)
        : await _transport.RequestAsync(node, message, cancellationToken).ConfigureAwait(false);

    public void CountDropped(string reason) => _dropped.Add(1, new KeyValuePair<string, object?>("reason", reason));

    public void CountRetried(string reason) => _retried.Add(1, new KeyValuePair<string, object?>("reason", reason));

    public void Dispose() => _meter.Dispose();

    private async Task SendAsync(string node, byte[] message)
    {
        try
        {
            if (node == Options.Name && Own is not null)
            {
                await Own(message).ConfigureAwait(false);
            }
            else
            {
                await _transport.SendAsync(node, message).ConfigureAwait(false);
            }
        }
#pragma warning disable CA1031 // A send is at most once and nobody waits for it, so any loss is counted rather than thrown.
        catch (Exception)
#pragma warning restore CA1031
        {
            CountDropped("transport");
        }
    }
}
