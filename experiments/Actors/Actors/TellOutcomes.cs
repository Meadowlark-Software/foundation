namespace Meadowlark.Foundation.Actors;

/// <summary>One instance of each outcome, so a tell allocates none.</summary>
/// <remarks>Static: a lookup table of immutable values.</remarks>
internal static class TellOutcomes
{
    public static readonly TellOutcome Delivered = new TellOutcome.Delivered();

    public static readonly TellOutcome MailboxFull = new TellOutcome.MailboxFull();

    public static readonly TellOutcome Stopped = new TellOutcome.Stopped();
}
