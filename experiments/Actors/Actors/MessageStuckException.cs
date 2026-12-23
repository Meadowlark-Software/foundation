namespace Meadowlark.Foundation.Actors;

/// <summary>Tells <see cref="ActorNodeOptions.ActorFailed"/> of a message sent with <c>Send</c> that its receiver keeps failing to handle.</summary>
public sealed class MessageStuckException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="MessageStuckException"/> class.</summary>
    /// <param name="message">Which message, and what became of it.</param>
    /// <param name="innerException">What the handler threw, where that is known.</param>
    public MessageStuckException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
