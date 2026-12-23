namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>The network as a process sees it that can freeze: what it was sending goes once it thaws, and what it is sent is lost.</summary>
internal sealed class FreezingTransport : IActorTransport
{
    private readonly InMemoryNetwork _network;
    private TaskCompletionSource _thawed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private IAsyncDisposable? _listening;
    private int _held;

    public FreezingTransport(InMemoryNetwork network)
    {
        _network = network;
        _thawed.SetResult();
    }

    /// <summary>Gets how many requests wait for the thaw.</summary>
    public int Held => _held;

    /// <summary>Has what is sent from now on wait.</summary>
    public void Freeze() => _thawed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Has what is sent to the process be lost, so that another can take its name.</summary>
    public async Task GoDeafAsync()
    {
        if (_listening is not null)
        {
            await _listening.DisposeAsync();
        }
    }

    public void Thaw() => _thawed.TrySetResult();

    public async ValueTask<IAsyncDisposable> ListenAsync(
        string node, Func<ReadOnlyMemory<byte>, ValueTask<byte[]>> receive, CancellationToken cancellationToken) =>
        _listening = await _network.ListenAsync(node, receive, cancellationToken);

    public async ValueTask SendAsync(string node, byte[] message)
    {
        await _thawed.Task;
        await _network.SendAsync(node, message);
    }

    public async ValueTask<byte[]?> RequestAsync(string node, byte[] message, CancellationToken cancellationToken)
    {
        // Cancelling does not stop it, as a frozen process cannot.
        Interlocked.Increment(ref _held);
        await _thawed.Task;
        Interlocked.Decrement(ref _held);
        return await _network.RequestAsync(node, message, CancellationToken.None);
    }
}
