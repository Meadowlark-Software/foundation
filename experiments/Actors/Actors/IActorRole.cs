namespace Meadowlark.Foundation.Actors;

/// <summary>
/// What every actor is, whatever its role. Implement one of <see cref="IActor{TMessage}"/>, <see cref="ISavedActor{TMessage, TState}"/>,
/// <see cref="IProjection{TEvent, TMessage, TState}"/> or <see cref="IReaction{TEvent}"/>, each of which is given a context of its own.
/// </summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
/// <remarks>Only those can implement it, so there is no other role.</remarks>
public interface IActorRole<TMessage>
{
#pragma warning disable CA1000 // It is called by the runtime, on the type it is given, and never needs its type argument written.
    /// <summary>Gets the events that actors of the class are given, which the generator writes, or <see langword="null"/> if they are given none.</summary>
    static virtual EventReading? Reads => null;
#pragma warning restore CA1000

    /// <summary>Handles one message, with the context of the actor's role.</summary>
    internal ValueTask ReceiveAsync(TMessage message, CellContext<TMessage> context);

    /// <summary>Handles a lifecycle signal, in the same order as messages.</summary>
    internal ValueTask SignalAsync(Signal signal, CellContext<TMessage> context);

    /// <summary>Handles an event.</summary>
    internal ValueTask ReceiveEventAsync(GivenEvent given, CellContext<TMessage> context) =>
        throw new InvalidOperationException($"{GetType().Name} was given an event, but reads none.");
}
