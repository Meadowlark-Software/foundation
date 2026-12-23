namespace Meadowlark.Foundation.Actors;

/// <summary>How far a kind's events have been given, by the node that reads them, for all that goes on at the same time there.</summary>
internal sealed class FeedProgress : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TaskCompletionSource _lost = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly INodeStore _store;
    private readonly string _kind;
    private volatile FeedPosition _position;

    public FeedProgress(FeedPosition position, INodeStore store, string kind)
    {
        _position = position;
        _store = store;
        _kind = kind;
    }

    /// <summary>Gets what was last saved.</summary>
    public FeedPosition Position => _position;

    /// <summary>Gets a task that completes once another has saved its own position, as when this node was frozen. Then all must be read anew.</summary>
    public Task Lost => _lost.Task;

    public void Dispose() => _gate.Dispose();

    /// <summary>Saves a change, which nothing else can come between.</summary>
    /// <param name="change">Does what the change is of, and gives the new position, or <see langword="null"/> to leave it.</param>
    /// <param name="stopping">Stops the wait for others' changes.</param>
    /// <returns>Whether a change was saved.</returns>
    public async Task<bool> ChangeAsync(Func<FeedPosition, Task<FeedPosition?>> change, CancellationToken stopping)
    {
        await _gate.WaitAsync(stopping).ConfigureAwait(false);
        try
        {
            if (await change(_position).ConfigureAwait(false) is not { } next)
            {
                return false;
            }

            if (await next.SaveAsync(_store, _kind).ConfigureAwait(false) is not { } saved)
            {
                _lost.TrySetResult();
                return false;
            }

            _position = saved;
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }
}
