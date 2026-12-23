namespace Meadowlark.Foundation.Actors;

/// <summary>What delivering saved messages needs of a node. Each gives <see langword="null"/> once done, or a word for why not.</summary>
internal interface INodeActors
{
    /// <summary>The word for a kind that no node serves now.</summary>
    const string NotServed = "NotServed";

    /// <summary>Tells whether an actor is this node's now.</summary>
    bool IsHere(ActorPath actor);

    /// <summary>Has a receiver, on any node, handle a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="command">Which it is of its sender's.</param>
    /// <param name="failures">How many times its handler has failed.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>As the others, and what came back once done.</returns>
    Task<(string? Reason, SentAnswer Answer)> DeliverAsync(UnsentMessage message, CommandId command, int failures, CancellationToken cancellationToken);

    /// <summary>Has a sender on this node, started if need be, save that a message was handled, along with what it does on the reply.</summary>
    Task<string?> ForgetAsync(ActorPath sender, CommandId command, SentAnswer answer);

    /// <summary>Has an actor of this node, started if need be, handle a reminder that is due.</summary>
    Task<string?> RemindAsync(ActorPath actor, Reminder reminder);

    /// <summary>
    /// Tells a receiver, on any node, that a command it handled will not be given again. If that is lost, the receiver only
    /// remembers the command for longer than it needs to.
    /// </summary>
    void Finish(string kind, string key, CommandId command);

    /// <summary>Has an actor that this node let go of read its state again where it is now, as this node may have saved it last.</summary>
    Task<string?> HandOverAsync(ActorPath actor, CancellationToken cancellationToken);

    /// <summary>Has an actor, on any node, try a message it set aside again, or drop it.</summary>
    /// <returns>Whether it did, and is rid of the message.</returns>
    Task<bool> SettleSetAsideAsync((string Kind, string Key) actor, CommandId command, bool isRetry, CancellationToken cancellationToken);

    /// <summary>Tells whoever runs this node that an actor keeps failing at something, which goes on being tried.</summary>
    void ReportStuck(string kind, string key, string problem);

    /// <summary>Starts an actor of this node if it has messages unsent, which starting it sends, or set aside, which that has it try.</summary>
    Task<string?> StartIfUnsentAsync(ActorPath actor);

    /// <summary>Starts every actor this node owns that has messages unsent or set aside.</summary>
    Task<string?> StartAllUnsentAsync(CancellationToken cancellationToken);
}
