namespace Meadowlark.Foundation.Actors;

/// <summary>An actor's mailbox and supervision, given by whoever spawns it.</summary>
public sealed record SpawnOptions
{
    /// <summary>Gets the options an actor takes when none are given.</summary>
    public static SpawnOptions Default { get; } = new();

    /// <summary>Gets how many messages the mailbox holds before <see cref="IActorRef{TMessage}.Tell"/> refuses one.</summary>
    public int MailboxCapacity { get; init; } = 1024;

    /// <summary>Gets how long an ask or delivery waits when the caller does not say.</summary>
    public TimeSpan ReplyTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets what happens when the actor fails; by default it restarts, at most three times a minute.</summary>
    public SupervisionStrategy Supervision { get; init; } =
        static (_, _) => new SupervisorDirective.Restart(MaxRestarts: 3, Within: TimeSpan.FromMinutes(1));
}
