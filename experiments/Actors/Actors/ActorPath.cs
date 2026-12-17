namespace Meadowlark.Foundation.Actors;

/// <summary>Where an actor sits in its hierarchy, such as <c>/orders/order-42</c>.</summary>
public sealed record ActorPath
{
    private ActorPath(ActorPath? parent, string name)
    {
        if (name.Length == 0 || name.Contains('/', StringComparison.Ordinal))
        {
            throw new ArgumentException($"An actor's name must be non-empty and contain no '/', but was '{name}'.", nameof(name));
        }

        Parent = parent;
        Name = name;
    }

    /// <summary>Gets the parent's path, or <see langword="null"/> for a top-level actor.</summary>
    public ActorPath? Parent { get; }

    /// <summary>Gets the actor's name, unique among its siblings.</summary>
    public string Name { get; }

    /// <inheritdoc/>
    public override string ToString() => $"{Parent}/{Name}";

    internal static ActorPath TopLevel(string name) => new(null, name);

    internal ActorPath Child(string name) => new(this, name);
}
