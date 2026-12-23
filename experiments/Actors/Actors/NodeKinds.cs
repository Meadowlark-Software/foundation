namespace Meadowlark.Foundation.Actors;

/// <summary>The kinds one node serves.</summary>
internal sealed class NodeKinds
{
    private readonly Dictionary<string, IServedKind> _served = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Names => _served.Keys;

    public void Add(string kind, IServedKind served) => _served.Add(kind, served);

    /// <returns>The kind, or <see langword="null"/> if this node does not serve it.</returns>
    public IServedKind? Find(string kind) => _served.GetValueOrDefault(kind);

    /// <summary>Gives the kind of an actor of this node, whose path is its kind and key.</summary>
    public IServedKind Of(ActorPath actor) => _served[actor.Parent!.Name]; // Not null, as only one found by kind and key has anything saved.

    public Task StopAsync() => Task.WhenAll(_served.Values.Select(served => served.StopAsync()));

    /// <summary>Stops the actors that another node owns now.</summary>
    public void StopMoved(Func<ActorPath, bool> isHere)
    {
        foreach (var served in _served.Values)
        {
            served.StopMoved(isHere);
        }
    }
}
