namespace Meadowlark.Foundation.Actors;

/// <summary>Marks a union of events, and names their stream and the type of what they are about.</summary>
/// <typeparam name="TKey">What an event is about, such as an order's ID: as for <see cref="WireProtocolAttribute{TKey}"/>.</typeparam>
/// <remarks>
/// The generator writes the union's codec and a static <c>Stream</c> on it. An event is kept for good, so a change that cannot read
/// the old ones fails the build. An event has no reply; what it holds is restricted as a message's is.
/// </remarks>
[AttributeUsage(AttributeTargets.Struct)]
public sealed class EventStreamAttribute<TKey> : Attribute
{
    /// <summary>Initializes a new instance of the <see cref="EventStreamAttribute{TKey}"/> class.</summary>
    /// <param name="name">The stream's name, such as <c>order-events</c>: lowercase letters, digits, and hyphens.</param>
    public EventStreamAttribute(string name)
    {
        Name = name;
    }

    /// <summary>Gets the stream's name.</summary>
    public string Name { get; }
}
