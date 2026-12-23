namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>One node's way into the test's network.</summary>
internal sealed class TestTransport : IActorTransport, IAsyncDisposable
{
    private readonly TestNetwork _network;
    private readonly string _name;

    public TestTransport(TestNetwork network, string name)
    {
        _network = network;
        _name = name;
    }

    public ValueTask<IAsyncDisposable> ListenAsync(
        string node, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive, CancellationToken cancellationToken)
    {
        _network.Listen(node, receive);
        return ValueTask.FromResult<IAsyncDisposable>(this);
    }

    public async ValueTask SendAsync(string node, byte[] message) => await _network.SendAsync(node, message).ConfigureAwait(false);

    public async ValueTask<byte[]?> RequestAsync(string node, byte[] message, CancellationToken cancellationToken)
    {
        // A node that starts asks whether another has its name, and none does. It sends itself nothing else this way.
        return node == _name ? null : await _network.CarryAsync(node, message).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        _network.StopListening(_name);
        return ValueTask.CompletedTask;
    }
}
