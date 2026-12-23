namespace Meadowlark.Foundation.Actors;

/// <summary>Tells <see cref="ActorNodeOptions.ActorFailed"/> of an event that a projection or reaction failed to handle, which it is given again until it does.</summary>
public sealed class EventFailedException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="EventFailedException"/> class.</summary>
    /// <param name="message">Which event it was.</param>
    /// <param name="innerException">What the handler threw, or why its state could not be saved.</param>
    public EventFailedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
