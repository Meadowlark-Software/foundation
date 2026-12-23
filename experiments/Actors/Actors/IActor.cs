namespace Meadowlark.Foundation.Actors;

/// <summary>A worker: an actor that keeps nothing, so it may start others, set timers, and stop, and is lost with its process.</summary>
/// <typeparam name="TMessage">The actor's protocol: a union of every message it accepts.</typeparam>
/// <remarks>
/// It is started by whoever needs it, with <c>Spawn</c>, or served by a node, such as to call an outside service. One that must
/// remember anything is an <see cref="ISavedActor{TMessage, TState}"/>.
/// </remarks>
public interface IActor<TMessage> : IActorRole<TMessage>
{
    /// <summary>Handles one message. The next waits until the returned task completes.</summary>
    /// <param name="message">The message.</param>
    /// <param name="context">The actor's own context, valid only while it handles a message or signal.</param>
    /// <returns>A task that completes when the message is handled.</returns>
    ValueTask Receive(TMessage message, IActorContext<TMessage> context);

    /// <summary>Handles a lifecycle signal, in the same order as messages.</summary>
    /// <param name="signal">The signal.</param>
    /// <param name="context">The actor's own context.</param>
    /// <returns>A task that completes when the signal is handled.</returns>
    ValueTask OnSignal(Signal signal, IActorContext<TMessage> context) => ValueTask.CompletedTask;

    ValueTask IActorRole<TMessage>.ReceiveAsync(TMessage message, CellContext<TMessage> context) => Receive(message, context);

    ValueTask IActorRole<TMessage>.SignalAsync(Signal signal, CellContext<TMessage> context) => OnSignal(signal, context);
}
