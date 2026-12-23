namespace Meadowlark.Foundation.Actors;

/// <summary>An actor that publishes events, whatever they are. Implement <see cref="IPublisher{TEvent}"/>.</summary>
public interface IPublisher;

/// <summary>Marks an actor that publishes events about itself, and is the only kind that publishes them.</summary>
/// <typeparam name="TEvent">The union of events, marked with <see cref="EventStreamAttribute{TKey}"/>, whose key is of the type of this actor's.</typeparam>
/// <remarks>
/// The generator then writes a <c>Publish</c> for the actor's context that takes only the event, and gives it the actor's own key.
/// As one actor publishes all there is about a key, those events are in the order in which they happened.
/// </remarks>
public interface IPublisher<TEvent> : IPublisher;
