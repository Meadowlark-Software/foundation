namespace Meadowlark.Foundation.Actors;

/// <summary>An actor that a node finds by its key, and whose state is kept: whatever it does is saved first, and then happens.</summary>
/// <typeparam name="TMessage">The actor's protocol: a union of every message it accepts, marked with <see cref="WireProtocolAttribute{TKey}"/>.</typeparam>
/// <typeparam name="TState">The state: an immutable positional record of what a message can hold.</typeparam>
/// <remarks>Its context has nothing that a crash would lose without a word, except <c>Run</c>, for work whose loss does no harm.</remarks>
public interface ISavedActor<TMessage, TState> : IActorRole<TMessage>, IStateful<TState>
{
    /// <summary>Handles one message. The next waits until the returned task completes.</summary>
    /// <param name="message">The message.</param>
    /// <param name="context">The actor's own context, valid only while it handles a message or signal.</param>
    /// <returns>A task that completes when the message is handled.</returns>
    ValueTask Receive(TMessage message, ISavedContext<TMessage> context);

    /// <summary>Handles a lifecycle signal, in the same order as messages.</summary>
    /// <param name="signal">The signal.</param>
    /// <param name="context">The actor's own context.</param>
    /// <returns>A task that completes when the signal is handled.</returns>
    ValueTask OnSignal(Signal signal, ISavedContext<TMessage> context) => ValueTask.CompletedTask;

    ValueTask IActorRole<TMessage>.ReceiveAsync(TMessage message, CellContext<TMessage> context) => Receive(message, context);

    ValueTask IActorRole<TMessage>.SignalAsync(Signal signal, CellContext<TMessage> context) => OnSignal(signal, context);

    ValueTask IActorRole<TMessage>.ReceiveEventAsync(GivenEvent given, CellContext<TMessage> context) => this is IReactionHandler<TMessage> handler
        ? handler.ReceiveEvent(given, context)
        : throw new InvalidOperationException($"{GetType().Name} was given an event, but is no reaction.");
}
