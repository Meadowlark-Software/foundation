namespace Meadowlark.Foundation.Actors;

/// <summary>Whether a projection or reaction caught up with the events that it was waited for to handle.</summary>
public closed record CatchUpOutcome
{
    /// <summary>It has handled them all.</summary>
    public sealed record CaughtUp : CatchUpOutcome;

    /// <summary>
    /// It had not handled them all in time. It goes on, unless one of them cannot be handled, of which <see cref="ActorNodeOptions.ActorFailed"/>
    /// is told.
    /// </summary>
    public sealed record TimedOut : CatchUpOutcome;

    /// <summary>It has not handled them all, and will not for now, as no node serves its kind.</summary>
    public sealed record NotServed : CatchUpOutcome;

    /// <summary>Returns if it caught up, for a caller to which anything else is a bug.</summary>
    /// <exception cref="InvalidOperationException">It did not.</exception>
    public void Require()
    {
        if (this is not CaughtUp)
        {
            throw new InvalidOperationException(this is NotServed
                ? "Expected the kind to catch up with its events, but no node serves it."
                : $"Expected the kind to catch up with its events, but it did not in time. If it stays behind, {nameof(ActorNodeOptions.ActorFailed)} was told why, on the node that reads them.");
        }
    }
}
