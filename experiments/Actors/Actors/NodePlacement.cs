namespace Meadowlark.Foundation.Actors;

/// <summary>
/// Which node owns each actor, as one node sees it: by a fixed rule, or shared out among those that say they run. One of those that
/// says nothing for a while is taken off, and its actors go to the others. A kind that is served by several builds is only shared out among
/// the nodes with the newest, as older code could not read what that writes.
/// </summary>
internal sealed class NodePlacement
{
    // Longer than NodeName trusts its claim for, so that a node has stopped by itself before others take its actors.
    private static readonly TimeSpan SilentFor = TimeSpan.FromSeconds(20);

    // One that did not look for longer than this cannot say that another was silent meanwhile.
    private static readonly TimeSpan LongestGap = NodeName.CheckEvery * 2;

    private readonly Lock _gate = new();
    private readonly Dictionary<string, (ulong Revision, long Since)> _seen = new(StringComparer.Ordinal);
    private readonly string _node;
    private readonly IActorPlacement? _fixed;
    private readonly INodeClaims? _claims;
    private readonly TimeProvider _time;
    private volatile IReadOnlyList<NodeClaim> _nodes = [];
    private Task _refreshing = Task.CompletedTask;
    private long _asked;
    private long _listing;
    private long? _listedAt;

    private NodePlacement(string node, IActorPlacement? rule, INodeClaims? claims, TimeProvider time)
    {
        _node = node;
        _fixed = rule;
        _claims = claims;
        _time = time;
    }

    /// <summary>Gets or sets what is run when a node came, went or started again, before anyone else sees that it did.</summary>
    public Action? Changed { get; set; }

    /// <summary>Gets a value indicating whether actors move as nodes come and go.</summary>
    public bool IsMoving => _claims is not null;

    /// <summary>Gets the names of the other nodes.</summary>
    public IEnumerable<string> Others => _nodes.Select(each => each.Node).Where(each => each != _node);

    public static NodePlacement Fixed(string node, IActorPlacement rule, TimeProvider time) => new(node, rule, null, time);

    public static NodePlacement Shared(string node, INodeClaims claims, TimeProvider time) => new(node, null, claims, time);

    /// <returns>The node's name, or <see langword="null"/> while none serves the kind.</returns>
    public string? OwnerOf(string kind, string key) => _fixed is not null
        ? _fixed.OwnerOf(kind, key)
        : RendezvousPlacement.Choose(Newest(kind), kind, key);

    public bool IsHere(ActorPath actor) => actor.Parent is not { } kind || OwnerOf(kind.Name, actor.Name) == _node;

    // Two builds that started at the same moment may be of one generation, and then the build itself decides, for all nodes alike.
    private IEnumerable<string> Newest(string kind)
    {
        var claims = _nodes.SelectMany(node => node.Kinds.Where(each => each.Kind == kind).Select(each => (node.Node, each.Generation, each.Build))).ToList();
        var (_, generation, build) = claims.OrderByDescending(each => each.Generation).ThenByDescending(each => each.Build, StringComparer.Ordinal).FirstOrDefault();
        return claims.Where(each => each.Generation == generation && each.Build == build).Select(each => each.Node);
    }

    /// <summary>Sees which nodes there are now, if any may come and go.</summary>
    /// <returns>A task that completes when what was so at the call is known.</returns>
    public Task RefreshAsync()
    {
        if (_claims is null)
        {
            return Task.CompletedTask;
        }

        lock (_gate)
        {
            // One listing does for all who asked before it began.
            var asked = ++_asked;
            return _refreshing = RefreshAfterAsync(_refreshing, asked, _claims);
        }
    }

    private async Task RefreshAfterAsync(Task last, long asked, INodeClaims claims)
    {
        await last.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ForceYielding);
        lock (_gate)
        {
            if (last.IsCompletedSuccessfully && _listing >= asked)
            {
                return;
            }

            _listing = _asked;
        }

        var listed = await claims.ListAsync(CancellationToken.None).ConfigureAwait(false);
        var nodes = new List<NodeClaim>();
        foreach (var claim in listed)
        {
            if (claim.Node == _node || !IsSilent(claim) || !await claims.ReleaseAsync(claim).ConfigureAwait(false))
            {
                nodes.Add(claim);
            }
        }

        _listedAt = _time.GetTimestamp();
        var before = _nodes;
        _nodes = nodes;
        if (!Runs(before).SetEquals(Runs(nodes)))
        {
            Changed?.Invoke();
        }
    }

    // By how often this node sees the claim saved again, so that no two clocks need to agree.
    private bool IsSilent(NodeClaim claim)
    {
        var now = _time.GetTimestamp();
        if (_listedAt is not { } listedAt || _time.GetElapsedTime(listedAt, now) > LongestGap
            || !_seen.TryGetValue(claim.Node, out var seen) || seen.Revision != claim.Revision)
        {
            _seen[claim.Node] = (claim.Revision, now);
            return false;
        }

        return _time.GetElapsedTime(seen.Since, now) > SilentFor;
    }

    private static HashSet<string> Runs(IEnumerable<NodeClaim> nodes) =>
        nodes.Select(each => $"{each.Node} {each.Run}: {string.Join(' ', each.Kinds.Select(kind => $"{kind.Kind} {kind.Generation} {kind.Build}").Order(StringComparer.Ordinal))}").ToHashSet(StringComparer.Ordinal);
}
