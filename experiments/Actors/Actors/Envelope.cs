namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's mailbox holds.</summary>
internal closed record Envelope<TMessage>
{
    /// <param name="Handled">Told what became of the message, when its sender waits for that.</param>
    public sealed record Message(TMessage Value, TaskCompletionSource<DeliveryOutcome>? Handled) : Envelope<TMessage>;

    public sealed record SystemSignal(Signal Signal) : Envelope<TMessage>;

    public sealed record ChildEscalated(Exception Error) : Envelope<TMessage>;

    public sealed record StopRequested : Envelope<TMessage>;
}
