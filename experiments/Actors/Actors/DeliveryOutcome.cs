namespace Meadowlark.Foundation.Actors;

/// <summary>Whether an actor handled a message.</summary>
public closed record DeliveryOutcome
{
    /// <summary>The handler completed.</summary>
    public sealed record Handled : DeliveryOutcome;

    /// <summary>The handler threw, or its actor's state could not be saved, which is the actor's supervision to deal with.</summary>
    public sealed record Failed : DeliveryOutcome;

    /// <summary>The message was not accepted, or the actor stopped before reaching it.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record NotAccepted(TellOutcome Reason) : DeliveryOutcome;

    /// <summary>The message was not handled in time. It may still be.</summary>
    public sealed record TimedOut : DeliveryOutcome;
}
