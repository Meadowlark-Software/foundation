namespace Meadowlark.Foundation.Actors;

/// <summary>Marks a message union whose actors may live in another process, and names their kind and the type of their keys.</summary>
/// <typeparam name="TKey">
/// What finds an actor of the kind: a record of one <see cref="string"/>, <see cref="Guid"/>, <see cref="int"/> or
/// <see cref="long"/>, so that no other kind's key can be taken for it, or one of those itself.
/// </typeparam>
/// <remarks>
/// The generator writes the union's codec and a static <c>Kind</c> on it. Every case must be a positional record of
/// primitives, enums, nullables, <see cref="IReadOnlyList{T}"/>, unions and other such records, and so must the
/// reply of one that is an <see cref="IRequest{TReply}"/>; anything else fails the build. The names of the kind, the cases and their
/// properties are the wire format, so renaming one breaks processes built before it.
/// </remarks>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class WireProtocolAttribute<TKey> : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="WireProtocolAttribute{TKey}"/> class.</summary>
    /// <param name="kind">The kind's name, such as <c>accounts</c>: lowercase letters, digits and hyphens.</param>
    public WireProtocolAttribute(string kind)
    {
        Kind = kind;
    }

    /// <summary>Gets the kind's name.</summary>
    public string Kind { get; }
}
