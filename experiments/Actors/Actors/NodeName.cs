namespace Meadowlark.Foundation.Actors;

/// <summary>
/// A node's claim to its name, in the store all nodes share. One that froze, while another took its name or its actors, finds
/// out here before it sends anything again.
/// </summary>
internal sealed class NodeName : IAsyncDisposable
{
    // Often enough that nothing waits for a check, unless the process was frozen or the store does not answer.
    public static readonly TimeSpan CheckEvery = TimeSpan.FromSeconds(5);

    // Added to this, a message may take Delivery.LongestAge to be handled, and clocks may differ by the rest of the minute
    // for which its receiver remembers it.
    private static readonly TimeSpan TrustedFor = TimeSpan.FromSeconds(15);

    private readonly CancellationTokenSource _stopping = new();
    private readonly NodeLink _link;
    private readonly INodeClaims? _claims;
    private readonly NodePlacement _placement;
    private NodeClaim _claim;
    private DateTimeOffset _checked;
    private volatile bool _isLost;
    private Task _checking = Task.CompletedTask;

    public NodeName(NodeLink link, INodeClaims? claims, NodePlacement placement)
    {
        _link = link;
        _claims = claims;
        _placement = placement;
        _claim = new NodeClaim(Node: link.Options.Name, Run: Guid.CreateVersion7().ToString("N"), Kinds: [], Revision: 0);
    }

    /// <summary>Takes the name, from any other that has it.</summary>
    /// <param name="kinds">What the node serves, and by which build.</param>
    /// <param name="lost">Told once if another then takes it, or this node is taken off for having been silent.</param>
    public async Task ClaimAsync(IReadOnlyDictionary<string, string> kinds, Action lost)
    {
        if (_claims is not null)
        {
            var now = _link.Time.GetUtcNow();
            var others = await _claims.ListAsync(CancellationToken.None).ConfigureAwait(false);
            var known = others.SelectMany(each => each.Kinds).ToLookup(each => each.Kind, StringComparer.Ordinal);
            var claim = _claim with { Kinds = [.. kinds.Select(each => new KindClaim(each.Key, each.Value, GenerationOf(each.Value, known[each.Key])))] };
            _claim = claim with { Revision = await _claims.ClaimAsync(claim).ConfigureAwait(false) };
            await _placement.RefreshAsync().ConfigureAwait(false);
            _checked = now;
            _checking = Task.Run(() => KeepCheckingAsync(_claims, lost));
        }
    }

    /// <summary>Tells whether the name was still this node's a few seconds ago at most, by the wall clock, which runs on while a process is frozen.</summary>
    public async Task<bool> IsHeldAsync()
    {
        if (_claims is null || _isLost || (_link.Time.GetUtcNow() - _checked).Duration() < TrustedFor)
        {
            return !_isLost;
        }

        return await CheckAsync(_claims).ConfigureAwait(false);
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
        if (_claims is null || _claim.Revision == 0 || _isLost)
        {
            return;
        }

        try
        {
            await _claims.ReleaseAsync(_claim).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The next node of this name takes a claim that stays, or another takes it off.
        catch (Exception)
#pragma warning restore CA1031
        {
            // As above.
        }
    }

    // One more of a build that others run is as old as they are. Any other is newer than all there are.
    private static long GenerationOf(string build, IEnumerable<KindClaim> known)
    {
        var claims = known.ToList();
        return claims.Where(each => each.Build == build).Select(each => (long?)each.Generation).Max()
            ?? claims.Select(each => each.Generation).DefaultIfEmpty().Max() + 1;
    }

    private async Task<bool> CheckAsync(INodeClaims claims)
    {
        var now = _link.Time.GetUtcNow();
        var claim = _claim;
        if (await claims.RenewAsync(claim).ConfigureAwait(false) is { } renewed)
        {
            _claim = claim with { Revision = renewed };
        }
        else if ((await claims.ListAsync(CancellationToken.None).ConfigureAwait(false)).FirstOrDefault(each => each.Run == claim.Run) is { } saved)
        {
            // It was renewed by another check at the same time, or by one whose answer was lost.
            _claim = saved;
        }
        else
        {
            _isLost = true;
            return false;
        }

        // An actor that moved is as bad to send for as a name that was lost, so one check is of both.
        await _placement.RefreshAsync().ConfigureAwait(false);
        _checked = now;
        return true;
    }

    private async Task KeepCheckingAsync(INodeClaims claims, Action lost)
    {
        while (!_isLost)
        {
            try
            {
                await Task.Delay(CheckEvery, _link.Time, _stopping.Token).ConfigureAwait(false);
                await CheckAsync(claims).ConfigureAwait(false);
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
