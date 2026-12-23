namespace Meadowlark.Foundation.Actors;

/// <summary>An actor's mailbox and supervision, given by whoever spawns it.</summary>
public sealed record SpawnOptions
{
    /// <summary>
    /// Gets how long an actor served by a node may have nothing to do before it stops, until the next message to its key
    /// starts it again. By default it is ten minutes for one that keeps its state and never for any other, which would
    /// forget what it holds; <see cref="Timeout.InfiniteTimeSpan"/> is never.
    /// </summary>
    /// <remarks>An actor with a timer, a child, or a watch on or by another actor is not idle.</remarks>
    public TimeSpan? IdleTimeout { get; init; }

    /// <summary>Gets the options an actor takes when none are given.</summary>
    public static SpawnOptions Default { get; } = new();

    /// <summary>Gets how many messages the mailbox holds before <see cref="IActorRef{TMessage}.Tell"/> refuses one.</summary>
    public int MailboxCapacity { get; init; } = 1024;

    /// <summary>Gets how long an ask or delivery waits when the caller does not say.</summary>
    public TimeSpan ReplyTimeout { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets how many times an actor that keeps its state may fail to handle a message sent with <c>Send</c> before it sets it
    /// aside and goes on to the sender's next, or <see langword="null"/>, the default, to keep trying and have those wait.
    /// </summary>
    /// <remarks>
    /// Either way <see cref="ActorNodeOptions.ActorFailed"/> is told. One set aside is saved with the state, and tried again
    /// each time the actor starts, so later messages are handled before it. That is wrong for an actor that relies on
    /// their order, such as one that is told to release what an earlier message has it reserve. A request whose sender handles the
    /// reply is never set aside.
    /// </remarks>
    public int? SetAsideAfter { get; init; }

    /// <summary>
    /// Gets a value indicating whether an actor that keeps its state starts again after each message, if it could have
    /// stopped for being idle, so that a test finds what it forgets.
    /// </summary>
    internal bool RestartsAfterEachMessage { get; init; }

    /// <summary>
    /// Gets what a test is told by of each failure, before anyone else is: the actor, the message if it is one that is tried
    /// again, and the error. It gives whether the actor is to blame, without which the message is not set aside.
    /// </summary>
    internal Func<ActorPath, CommandId?, Exception, bool>? Failing { get; init; }

    /// <summary>
    /// Gets what happens when the actor fails, or <see langword="null"/>, the default, to restart it and go on with the next
    /// message, however often. One that fails as it starts is restarted three times a minute, and then stops.
    /// </summary>
    /// <remarks>Whatever it says, <see cref="ActorNodeOptions.ActorFailed"/> is told first. An actor that stops drops the messages that wait for it.</remarks>
    public SupervisionStrategy? Supervision { get; init; }
}
