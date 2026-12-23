namespace Meadowlark.Foundation.Actors;

/// <summary>Whether a projection or reaction caught up with the events that it was waited for to handle.</summary>
public closed record CatchUpOutcome
{
    /// <summary>It has handled them all.</summary>
    public sealed record CaughtUp : CatchUpOutcome;

    /// <summary>It had not handled them all in time, but goes on.</summary>
    public sealed record TimedOut : CatchUpOutcome;

    /// <summary>
    /// It was given them all, but fails to handle one, of which <see cref="ActorNodeOptions.ActorFailed"/> is told. Those for the same key wait
    /// until it does, and others do not.
    /// </summary>
    public sealed record Held : CatchUpOutcome;

    /// <summary>It has not handled them all, and will not for now, as no node serves its kind.</summary>
    public sealed record NotServed : CatchUpOutcome;

    /// <summary>Returns if it caught up, for a caller to which anything else is a bug.</summary>
    /// <exception cref="InvalidOperationException">It did not.</exception>
    public void Require()
    {
        if (this is not CaughtUp)
        {
            throw new InvalidOperationException("Expected the kind to catch up with its events, but " + this switch
            {
                NotServed => "no node serves it.",
                Held => $"it fails to handle one. {nameof(ActorNodeOptions.ActorFailed)} was told why, where the actor lives.",
                _ => $"it did not in time. If it stays behind, {nameof(ActorNodeOptions.ActorFailed)} was told why, on the node that reads them.",
            });
        }
    }
}
