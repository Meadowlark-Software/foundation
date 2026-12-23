namespace Meadowlark.Foundation.Actors;

/// <summary>Defines which actors of a kind an event is for. Implement <see cref="IProjection{TEvent, TKey}"/> or <see cref="IReaction{TEvent, TKey}"/>.</summary>
/// <typeparam name="TEvent">The union of events.</typeparam>
/// <typeparam name="TKey">The type of the actors' keys.</typeparam>
public interface IReadsEvents<in TEvent, out TKey>
{
    /// <summary>Finds the actors an event is given to.</summary>
    /// <param name="given">The event.</param>
    /// <returns>Their keys, or none if the event is for nobody. One named twice is given the event once.</returns>
#pragma warning disable CA1000 // It is called by the runtime, on the type it is given, and never needs its type arguments written.
    static abstract IEnumerable<TKey> KeysOf(TEvent given);
#pragma warning restore CA1000
}
