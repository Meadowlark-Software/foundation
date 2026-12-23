using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>What an actor's mailbox holds.</summary>
internal closed record Envelope<TMessage>
{
    /// <summary>Gets the span that posted it, as a W3C traceparent, if it is traced.</summary>
    public string? Trace { get; init; } = Activity.Current?.Id;

    /// <param name="Value">The message, or none if it is an event, which the delivery then has.</param>
    public sealed record Message(TMessage? Value) : Envelope<TMessage>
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
    /// <param name="Answer">What came back.</param>
    /// <param name="Done">Told whether the actor saved that the message it sent was handled.</param>
    public sealed record SentHandled(CommandId Command, SentAnswer Answer, TaskCompletionSource<bool> Done) : Envelope<TMessage>;

    /// <param name="Request">Which request the actor sent.</param>
    /// <param name="Reply">The reply to it, which comes later than the request was handled.</param>
    /// <param name="Command">Which message of the replier's own it is.</param>
    /// <param name="Done">Told whether it is handled.</param>
    public sealed record LateReply(CommandId Request, byte[] Reply, CommandId Command, TaskCompletionSource<bool> Done) : Envelope<TMessage>;

    /// <param name="Command">Which reminder is due.</param>
    /// <param name="Done">Told whether the actor is rid of it.</param>
    public sealed record ReminderDue(CommandId Command, TaskCompletionSource<bool> Done) : Envelope<TMessage>;

    /// <param name="Command">Which message was set aside.</param>
    /// <param name="IsRetry">Whether to handle it now, rather than drop it.</param>
    /// <param name="Done">Told whether the actor is rid of it.</param>
    public sealed record SetAsideSettled(CommandId Command, bool IsRetry, TaskCompletionSource<bool> Done) : Envelope<TMessage>;

    /// <param name="Command">What its sender will not give again.</param>
    /// <param name="Wait">How long the sender waits for each answer.</param>
    public sealed record CommandFinished(CommandId Command, TimeSpan Wait) : Envelope<TMessage>;

    /// <summary>The actor was found marked, as one that may have work to finish.</summary>
    public sealed record FoundMarked : Envelope<TMessage>;

    /// <summary>The node that had the actor before has let go of it, and may have saved it since this one read its state.</summary>
    public sealed record SavedElsewhere : Envelope<TMessage>;

    /// <summary>A question of one who follows the actor, which takes no room in the mailbox, as it was let in before.</summary>
    /// <param name="Question">The question, with a new channel to its asker.</param>
    public abstract record FromFollower(Message Question) : Envelope<TMessage>;

    /// <summary>The question was answered with what its asker has.</summary>
    /// <param name="Question">As before.</param>
    /// <param name="Change">How often the actor had changed when it answered.</param>
    public sealed record SameReply(Message Question, long Change) : FromFollower(Question);

    /// <summary>The actor has changed since, so its answer may be another.</summary>
    /// <param name="Question">As before.</param>
    public sealed record AskedAgain(Message Question) : FromFollower(Question);

    public sealed record StopRequested : Envelope<TMessage>;
}
