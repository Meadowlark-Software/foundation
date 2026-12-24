namespace Meadowlark.Foundation.Actors;

/// <summary>What one process calls itself among the others.</summary>
public sealed record ActorNodeOptions
{
    /// <remarks>Static: it cannot change.</remarks>
    internal static readonly TimeSpan DefaultReplyTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Gets the node's name, which no other running process may have: letters, digits and hyphens.</summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets what tells this build of the actors from others, or <see langword="null"/> to go by the assemblies of each actor and its
    /// messages.
    /// </summary>
    /// <remarks>
    /// When a node starts with a build that the others do not have, all actors of the kinds it serves move to it, as only new code can read what
    /// both write. Give the version of the whole app if what is saved has records of yet other assemblies.
    /// </remarks>
    public string? Build { get; init; }

    /// <summary>Gets how long an ask or delivery to another node waits when the caller does not say.</summary>
    public TimeSpan ReplyTimeout { get; init; } = DefaultReplyTimeout;

    /// <summary>
    /// Gets what is told of each failure of this node's actors, such as to log it: whatever a handler throws, a state that cannot
    /// be read or saved, with a <see cref="MessageStuckException"/> a message that must arrive and is not handled for long, and
    /// with a <see cref="MessagesLostException"/> those lost with an actor that stopped.
    /// </summary>
    /// <remarks>
    /// Nobody else is told: one who asked learns only that it failed, and one who told, nothing. It is called on the actor's own
    /// time, so it should not take long, and what it throws is ignored.
    /// </remarks>
    public required Action<ActorPath, Exception> ActorFailed { get; init; }

    /// <summary>
    /// Gets what is told when another process has taken this node's name, or the others its actors, as they may when this one was frozen for a while.
    /// The node then stops by itself, as if disposed. Only one given an <see cref="INodeStore"/> can find out.
    /// </summary>
    public Action? Replaced { get; init; }

    /// <summary>Gets how long a message sent waits to be tried again at first, then twice that and so on; none in a test.</summary>
    internal TimeSpan FirstRetryDelay { get; init; } = TimeSpan.FromMilliseconds(100);
}
