namespace Meadowlark.Foundation.Actors;

/// <summary>An event on its way from a log to an actor that reads it, for generated code to read.</summary>
public sealed class GivenEvent
{
    private readonly byte[] _json;

    internal GivenEvent(byte[] json, string about, DateTimeOffset publishedAt)
    {
        _json = json;
        About = about;
        PublishedAt = publishedAt;
    }

    /// <summary>Gets what it is about, as text.</summary>
    internal string About { get; }

    internal DateTimeOffset PublishedAt { get; }

    internal ReadOnlyMemory<byte> Json => _json;

    /// <summary>Reads the event.</summary>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TKey">What an event is about.</typeparam>
    /// <param name="stream">The stream it is of.</param>
    /// <returns>The event.</returns>
    /// <exception cref="FormatException">It is none of this stream's.</exception>
    public TEvent Read<TEvent, TKey>(EventStream<TEvent, TKey> stream) => stream.Decode(Json) switch
    {
        DecodeOutcome<TEvent>.Decoded decoded => decoded.Message,
        DecodeOutcome<TEvent>.Malformed malformed => throw new FormatException(malformed.Reason),
    };

    /// <summary>Gets what is known of the event besides what it says.</summary>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TKey">What an event is about.</typeparam>
    /// <param name="stream">The stream it is of.</param>
    /// <returns>What it is about, and when it was published.</returns>
    /// <exception cref="FormatException">What it is about is no key of this stream's.</exception>
    public EventInfo<TKey> InfoOf<TEvent, TKey>(EventStream<TEvent, TKey> stream) => new(stream.DecodeKey(About), PublishedAt);
}
