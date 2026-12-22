namespace Meadowlark.Foundation.Actors;

/// <summary>An actor's state was changed by another copy of the actor, such as one on a node with another placement.</summary>
public sealed class ActorStateConflictException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="ActorStateConflictException"/> class.</summary>
    public ActorStateConflictException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ActorStateConflictException"/> class.</summary>
    /// <param name="message">What happened.</param>
    public ActorStateConflictException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="ActorStateConflictException"/> class.</summary>
    /// <param name="message">What happened.</param>
    /// <param name="innerException">What caused it.</param>
    public ActorStateConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
