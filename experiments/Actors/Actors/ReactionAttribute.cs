namespace Meadowlark.Foundation.Actors;

/// <summary>Names the kind of an <see cref="IReaction{TEvent}"/> that takes no messages, and the type of its keys.</summary>
/// <typeparam name="TKey">What finds an actor of the kind, as for <see cref="WireProtocolAttribute{TKey}"/>.</typeparam>
/// <remarks>The generator writes a static <c>Kind</c> on the class, to serve it by.</remarks>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ReactionAttribute<TKey> : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="ReactionAttribute{TKey}"/> class.</summary>
    /// <param name="kind">The kind's name, such as <c>suppliers</c>: lowercase letters, digits and hyphens.</param>
    public ReactionAttribute(string kind)
    {
        Kind = kind;
    }

    /// <summary>Gets the kind's name.</summary>
    public string Kind { get; }
}
