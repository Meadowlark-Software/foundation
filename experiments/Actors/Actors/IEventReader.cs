namespace Meadowlark.Foundation.Actors;

/// <summary>Defines how an actor's class is given events. The generator implements it for a projection or reaction.</summary>
/// <typeparam name="TEvent">The union of events.</typeparam>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IEventReader<in TEvent, out TMessage>
{
#pragma warning disable CA1000 // As for IReadsEvents.
    /// <summary>Gets a value indicating whether the events there already are given too.</summary>
    static abstract bool ReadsFromTheFirst { get; }

    /// <summary>Makes the message that an event is given as.</summary>
    /// <param name="given">The event.</param>
    /// <returns>The message.</returns>
    static abstract TMessage MessageOf(TEvent given);
#pragma warning restore CA1000
}
