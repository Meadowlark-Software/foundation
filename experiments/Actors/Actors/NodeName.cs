namespace Meadowlark.Foundation.Actors;

/// <summary>
/// A node's claim to its name, in the store all nodes share. One that froze, while another took its name, finds out here
/// before it sends anything again.
/// </summary>
internal sealed class NodeName : IAsyncDisposable
{
    // Added to this, a message may take Delivery.LongestAge to be handled, and clocks may differ by the rest of the minute
    // for which its receiver remembers it.
    private static readonly TimeSpan TrustedFor = TimeSpan.FromSeconds(15);

    // Often enough that nothing waits for a check, unless the process was frozen or the store does not answer.
    private static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);

    // Not a name the kind of an actor should have.
    private static readonly ActorPath Nodes = ActorPath.TopLevel("=nodes");

    private readonly CancellationTokenSource _stopping = new();
    private readonly NodeLink _link;
    private readonly IActorStore? _store;
    private readonly ActorPath _path;
    private ulong _claim;
    private DateTimeOffset _checked;
    private volatile bool _isLost;
    private Task _checking = Task.CompletedTask;

    public NodeName(NodeLink link, IActorStore? store)
    {
        _link = link;
        _store = store;
        _path = Nodes.Child(link.Options.Name);
    }

    /// <summary>Takes the name, from any other that has it.</summary>
    /// <param name="lost">Told once if another then takes it.</param>
    public async Task ClaimAsync(Action lost)
    {
        if (_store is not null)
        {
            var now = _link.Time.GetUtcNow();
            _claim = await _store.MarkAsync(_path).ConfigureAwait(false);
            _checked = now;
            _checking = Task.Run(() => KeepCheckingAsync(_store, lost));
        }
    }

    /// <summary>Tells whether the name was still this node's a few seconds ago at most, by the wall clock, which runs on while a process is frozen.</summary>
    public async Task<bool> IsHeldAsync()
    {
        if (_store is null || _isLost || (_link.Time.GetUtcNow() - _checked).Duration() < TrustedFor)
        {
            return !_isLost;
        }

        return await CheckAsync(_store).ConfigureAwait(false);
    }

    /// <summary>As <see cref="IsHeldAsync"/>, but goes on while the store cannot say, as what is received is not lost by that.</summary>
    public async Task<bool> MayReceiveAsync()
    {
        try
        {
            return await IsHeldAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // As the summary says.
        catch (Exception)
#pragma warning restore CA1031
        {
            return true;
        }
    }

    /// <summary>Gives the name up, if it is still this node's.</summary>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        await _checking.ConfigureAwait(false);
        _stopping.Dispose();
        if (_store is null || _claim == 0)
        {
            return;
        }

        try
        {
            await _store.UnmarkAsync(_path, _claim).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // A claim that stays does no harm, as the next node of this name takes it.
        catch (Exception)
#pragma warning restore CA1031
        {
            // As above.
        }
    }

    private async Task<bool> CheckAsync(IActorStore store)
    {
        var now = _link.Time.GetUtcNow();
        if (!await store.IsMarkedAsync(_path, _claim).ConfigureAwait(false))
        {
            _isLost = true;
            return false;
        }

        _checked = now;
        return true;
    }

    private async Task KeepCheckingAsync(IActorStore store, Action lost)
    {
        while (!_isLost)
        {
            try
            {
                await Task.Delay(CheckEvery, _link.Time, _stopping.Token).ConfigureAwait(false);
                await CheckAsync(store).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The store cannot say now, so it is asked again. Nothing is sent in between.
            catch (Exception)
#pragma warning restore CA1031
            {
                // As above.
            }
        }

        lost();
    }
}
