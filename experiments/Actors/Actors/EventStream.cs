namespace Meadowlark.Foundation.Actors;

/// <summary>Represents a stream of events that are kept, in order, for whoever reads them now or later.</summary>
/// <typeparam name="TEvent">The union of its events.</typeparam>
/// <typeparam name="TKey">What an event is about.</typeparam>
/// <remarks>The generator makes one for each union marked with <see cref="EventStreamAttribute{TKey}"/>, as its static <c>Stream</c>.</remarks>
#pragma warning disable CA1711 // It is a stream of events, and nobody would take it for one of bytes.
public sealed class EventStream<TEvent, TKey>
#pragma warning restore CA1711
{
    // The same as for a kind of actor, but its own type, so that nobody can send to a stream or publish to an actor.
    private readonly ActorKind<TEvent, TKey> _events;

    /// <summary>Initializes a new instance of the <see cref="EventStream{TEvent, TKey}"/> class.</summary>
    /// <param name="name">The stream's name.</param>
    /// <param name="key">How its keys are written.</param>
    /// <param name="wire">How its events are written.</param>
    public EventStream(string name, ActorKey<TKey> key, IWireValue<TEvent> wire)
    {
        _events = new ActorKind<TEvent, TKey>(name, key, wire, new WireReplies());
    }

    /// <summary>Gets the stream's name.</summary>
    public string Name => _events.Name;

    /// <summary>Writes an event as JSON, such as for another service to publish.</summary>
    /// <param name="value">The event.</param>
    /// <returns>The JSON, in UTF-8.</returns>
    public byte[] Encode(TEvent value) => _events.Encode(value);

    /// <summary>Reads an event.</summary>
    /// <param name="json">The JSON, in UTF-8.</param>
    /// <returns>The event, or what is wrong with it.</returns>
    public DecodeOutcome<TEvent> Decode(ReadOnlyMemory<byte> json) => _events.Decode(json);

    /// <summary>Writes what an event is about as text.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentException">The key is empty or contains <c>/</c>.</exception>
    public string EncodeKey(TKey key) => _events.EncodeKey(key);

    /// <summary>Gets what is known of the event that an actor is handling. Generated code calls it for a handler that takes an <see cref="EventInfo{TKey}"/>.</summary>
    /// <typeparam name="TMessage">The actor's protocol.</typeparam>
    /// <param name="context">The context that came with the event.</param>
    /// <returns>What it is about, and when it was published.</returns>
    /// <exception cref="InvalidOperationException">The event came from no stream, but was told to the actor as a message.</exception>
    public EventInfo<TKey> InfoOf<TMessage>(IActorContext<TMessage> context) => context is IGivenEvent { Event: { } given }
        ? InfoOf(given)
        : throw new InvalidOperationException($"An event of '{Name}' was told to '{context.Self.Path}' as a message, so nobody knows what it is about or when it was published. Publish it instead.");

    /// <exception cref="FormatException">The key is not one of this stream's.</exception>
    internal EventInfo<TKey> InfoOf(GivenEvent given) => _events.DecodeKey(given.Key) switch
    {
        DecodeOutcome<TKey>.Decoded decoded => new EventInfo<TKey>(decoded.Message, given.PublishedAt),
        DecodeOutcome<TKey>.Malformed malformed => throw new FormatException(malformed.Reason),
    };
}
