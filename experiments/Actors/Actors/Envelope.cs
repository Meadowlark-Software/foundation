namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's mailbox holds.</summary>
internal closed record Envelope<TMessage>
{
    /// <param name="Handled">Told what became of the message, when its sender waits for that.</param>
    /// <param name="Command">Which durable command it is, if one.</param>
    public sealed record Message(TMessage Value, TaskCompletionSource<DeliveryOutcome>? Handled, CommandId? Command) : Envelope<TMessage>;

    public sealed record SystemSignal(Signal Signal) : Envelope<TMessage>;

    public sealed record ChildEscalated(Exception Error) : Envelope<TMessage>;

    /// <param name="Done">Told whether the actor saved that the message it sent was handled.</param>
    public sealed record SentHandled(CommandId Command, TaskCompletionSource<bool> Done) : Envelope<TMessage>;

    public sealed record StopRequested : Envelope<TMessage>;
}
