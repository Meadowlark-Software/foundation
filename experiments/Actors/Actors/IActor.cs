namespace Meadowlark.Foundation.Actors;

/// <summary>An actor: state that only its own messages, handled one at a time, change.</summary>
/// <typeparam name="TMessage">The actor's protocol: a union of every message it accepts.</typeparam>
public interface IActor<TMessage>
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
}
