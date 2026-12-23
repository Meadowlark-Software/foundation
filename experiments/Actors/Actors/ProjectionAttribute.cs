namespace Meadowlark.Foundation.Actors;

/// <summary>Marks the union of questions that an <see cref="IProjection{TEvent, TMessage, TState}"/> answers, and names its kind and the type of its keys.</summary>
/// <typeparam name="TKey">What finds an actor of the kind, as for <see cref="WireProtocolAttribute{TKey}"/>.</typeparam>
/// <remarks>
/// The generator writes what it does for a <see cref="WireProtocolAttribute{TKey}"/>. As an answer may lack the latest events, each question
/// can be asked <c>after:</c> an actor, whose events the answer then has.
/// </remarks>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class ProjectionAttribute<TKey> : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="ProjectionAttribute{TKey}"/> class.</summary>
    /// <param name="kind">The kind's name, such as <c>item-sales</c>: lowercase letters, digits and hyphens.</param>
    public ProjectionAttribute(string kind)
    {
        Kind = kind;
    }

    /// <summary>Gets the kind's name.</summary>
    public string Kind { get; }
}
