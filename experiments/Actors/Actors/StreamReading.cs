namespace Meadowlark.Foundation.Actors;

/// <summary>How a class of actors is given the events of a stream. The generator makes one for a projection or reaction.</summary>
/// <typeparam name="TEvent">The union of events.</typeparam>
/// <typeparam name="TAbout">What an event is about.</typeparam>
/// <typeparam name="TKey">The type of the actors' keys.</typeparam>
public sealed class StreamReading<TEvent, TAbout, TKey> : EventReading<TKey>
{
    private readonly EventStream<TEvent, TAbout> _stream;
    private readonly Func<TEvent, EventInfo<TAbout>, IEnumerable<TKey>> _keysOf;

    /// <summary>Initializes a new instance of the <see cref="StreamReading{TEvent, TAbout, TKey}"/> class.</summary>
    /// <param name="stream">The stream.</param>
    /// <param name="keysOf">Finds the actors an event is given to, or none if it is for nobody.</param>
    /// <param name="isFromTheFirst">Whether the events there already are given too.</param>
    public StreamReading(EventStream<TEvent, TAbout> stream, Func<TEvent, EventInfo<TAbout>, IEnumerable<TKey>> keysOf, bool isFromTheFirst)
        : base(stream.Name, isFromTheFirst)
    {
        _stream = stream;
        _keysOf = keysOf;
    }

    internal override IEnumerable<TKey> KeysOf(GivenEvent given) => _keysOf(given.Read(_stream), given.InfoOf(_stream));
}
