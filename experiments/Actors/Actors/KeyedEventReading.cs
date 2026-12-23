namespace Meadowlark.Foundation.Actors;

/// <summary>Which events a class of actors is given, and which of its actors each is for.</summary>
/// <typeparam name="TKey">The type of the actors' keys.</typeparam>
public abstract class EventReading<TKey> : EventReading
{
    private protected EventReading(string stream, bool isFromTheFirst)
        : base(stream, isFromTheFirst)
    {
    }

    /// <summary>Finds the actors an event is given to. One named twice is given the event once.</summary>
    /// <exception cref="FormatException">The event cannot be read.</exception>
    internal abstract IEnumerable<TKey> KeysOf(GivenEvent given);
}
