namespace Meadowlark.Foundation.Actors.Testing;

/// <summary>Gives each actor a node of its own, so that nothing passes between two actors but JSON.</summary>
internal sealed class TestPlacement : IActorPlacement
{
    private readonly Lock _gate = new();
    private readonly Dictionary<(string Kind, string Key), string> _nodes = [];
    private readonly Dictionary<string, (string Kind, string Key)> _actors = new(StringComparer.Ordinal);

    public string OwnerOf(string kind, string key)
    {
        lock (_gate)
        {
            if (!_nodes.TryGetValue((kind, key), out var node))
            {
                node = $"{kind}-{_nodes.Count}";
                _nodes.Add((kind, key), node);
                _actors.Add(node, (kind, key));
            }

            return node;
        }
    }

    /// <summary>Finds the actor a node is for, or <see langword="null"/> for the test's own node.</summary>
    public ActorPath? ActorOn(string node)
    {
        lock (_gate)
        {
            return _actors.TryGetValue(node, out var actor) ? ActorPath.TopLevel(actor.Kind).Child(actor.Key) : null;
        }
    }
}
