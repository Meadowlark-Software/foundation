using System.Collections.Concurrent;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Nodes of one process that reach each other only through bytes, as over a real transport.</summary>
internal sealed class InMemoryNetwork : IActorTransport
{
    private readonly ConcurrentDictionary<string, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>>> _nodes = new(StringComparer.Ordinal);

    private int _answersToLose;

    /// <summary>Gets or sets the node that is not reached by what nobody waits for an answer to.</summary>
    public string? LoseSendsTo { get; set; }

    /// <summary>Has the next requests be received, but not answered.</summary>
    public void LoseAnswers(int count) => _answersToLose = count;

    public ValueTask<IAsyncDisposable> ListenAsync(
        string node, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive, CancellationToken cancellationToken)
    {
        Assert.True(_nodes.TryAdd(node, receive));
        return ValueTask.FromResult<IAsyncDisposable>(new Listening(this, node));
    }

    public async ValueTask SendAsync(string node, byte[] message)
    {
        if (node != LoseSendsTo && _nodes.TryGetValue(node, out var receive))
        {
            await receive(message);
        }
    }

    public async ValueTask<byte[]?> RequestAsync(string node, byte[] message, CancellationToken cancellationToken)
    {
        if (!_nodes.TryGetValue(node, out var receive))
        {
            return null;
        }

        var answer = await receive(message).AsTask().WaitAsync(cancellationToken);
        return Interlocked.Decrement(ref _answersToLose) >= 0 ? throw new TimeoutException("The answer was lost.") : answer;
    }

    private sealed class Listening : IAsyncDisposable
    {
        private readonly InMemoryNetwork _network;
        private readonly string _node;

        public Listening(InMemoryNetwork network, string node)
        {
            _network = network;
            _node = node;
        }

        public ValueTask DisposeAsync()
        {
            _network._nodes.TryRemove(_node, out _);
            return ValueTask.CompletedTask;
        }
    }
}
