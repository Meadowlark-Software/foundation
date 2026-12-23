namespace Meadowlark.Foundation.Actors;

/// <summary>Tells <see cref="ActorNodeOptions.ActorFailed"/> of messages that an actor had accepted, but stopped for a failure before it handled.</summary>
/// <remarks>Only those that nobody waits for: whoever asked or delivered one is told so.</remarks>
public sealed class MessagesLostException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="MessagesLostException"/> class.</summary>
    public MessagesLostException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MessagesLostException"/> class.</summary>
    /// <param name="message">How many there were.</param>
    public MessagesLostException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="MessagesLostException"/> class.</summary>
    /// <param name="message">How many there were.</param>
    /// <param name="innerException">What the actor stopped for.</param>
    public MessagesLostException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
