namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's mailbox holds.</summary>
internal closed record Envelope<TMessage>
{
    public sealed record Message(TMessage Value) : Envelope<TMessage>
    {
        /// <summary>Gets what is told what became of the message, when its sender waits for that.</summary>
        public TaskCompletionSource<DeliveryOutcome>? Handled { get; init; }

        /// <summary>Gets how it was delivered, if its sender waits until it is handled.</summary>
        public Delivery? Delivery { get; init; }

        /// <summary>Gets the <see cref="IReplyTo{TReply}"/> of a request that was asked.</summary>
        public object? ReplyTo { get; init; }
    }

    public sealed record SystemSignal(Signal Signal) : Envelope<TMessage>;

    public sealed record FailedOutside(Exception Error) : Envelope<TMessage>;

    /// <param name="Command">Which message it sent.</param>
    /// <param name="Reply">The reply, if it wants one.</param>
    /// <param name="Done">Told whether the actor saved that the message it sent was handled.</param>
    public sealed record SentHandled(CommandId Command, byte[]? Reply, TaskCompletionSource<bool> Done) : Envelope<TMessage>;

    /// <param name="Command">What its sender will not give again.</param>
    public sealed record CommandFinished(CommandId Command) : Envelope<TMessage>;

    public sealed record StopRequested : Envelope<TMessage>;
}
