namespace Meadowlark.Foundation.Actors;

/// <summary>The kinds one node serves.</summary>
internal sealed class NodeKinds
{
    private readonly Dictionary<string, IServedKind> _served = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _builds = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Names => _served.Keys;

    /// <summary>Gets which build of its code each kind is served by.</summary>
    public IReadOnlyDictionary<string, string> Builds => _builds;

    public void Add(string kind, string build, IServedKind served)
    {
        if (!_served.TryAdd(kind, served))
        {
            throw new InvalidOperationException($"A kind named '{kind}' is already served, and actors are found and saved by that name; give one of the two another in its [WireProtocol], or with As.");
        }

        _builds.Add(kind, build);
    }

    /// <returns>The kind, or <see langword="null"/> if this node does not serve it.</returns>
    public IServedKind? Find(string kind) => _served.GetValueOrDefault(kind);

    /// <summary>Gives the kind of an actor of this node, whose path is its kind and key.</summary>
    public IServedKind Of(ActorPath actor) => _served[actor.Parent!.Name]; // Not null, as only one found by kind and key has anything saved.

    public Task StopAsync() => Task.WhenAll(_served.Values.Select(served => served.StopAsync()));

    /// <summary>Stops the actors that another node owns now.</summary>
    /// <returns>Those, and when each has stopped.</returns>
    public IReadOnlyList<(ActorPath Actor, Task Stopped)> StopMoved(Func<ActorPath, bool> isHere) =>
        [.. _served.Values.SelectMany(served => served.StopMoved(isHere))];
}
