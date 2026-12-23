namespace Meadowlark.Foundation.Actors;

/// <summary>Defines how a reaction is given an event. The generator implements it for an <see cref="IReaction{TEvent}"/>.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
public interface IReactionHandler<TMessage>
{
    /// <summary>Handles an event.</summary>
    /// <param name="given">The event.</param>
    /// <param name="context">The actor's own context.</param>
    /// <returns>A task that completes when the event is handled.</returns>
    ValueTask ReceiveEvent(GivenEvent given, ISavedContext<TMessage> context);
}
