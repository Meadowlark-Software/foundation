namespace Meadowlark.Foundation.Actors;

/// <summary>Defines how an actor's class is given events. The generator implements it for a projection or reaction.</summary>
/// <typeparam name="TEvent">The union of events.</typeparam>
/// <typeparam name="TAbout">What an event is about.</typeparam>
/// <typeparam name="TKey">The type of the actors' keys.</typeparam>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IEventReader<TEvent, TAbout, TKey, TMessage>
{
#pragma warning disable CA1000 // It is called by the runtime, on the type it is given, and never needs its type arguments written.
    /// <summary>Gets a value indicating whether the events there already are given too.</summary>
    static abstract bool ReadsFromTheFirst { get; }

    /// <summary>Finds the actors an event is given to.</summary>
    /// <param name="given">The event.</param>
    /// <param name="info">What else is known of it.</param>
    /// <returns>Their keys, or none if the event is for nobody. One named twice is given the event once.</returns>
    static abstract IEnumerable<TKey> KeysOf(TEvent given, EventInfo<TAbout> info);

    /// <summary>Makes the message that an event is given as.</summary>
    /// <param name="given">The event.</param>
    /// <returns>The message.</returns>
    static abstract TMessage MessageOf(TEvent given);
#pragma warning restore CA1000
}
