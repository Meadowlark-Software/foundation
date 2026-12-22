namespace Meadowlark.Foundation.Actors;

/// <summary>What delivering saved messages needs of a node. Each gives <see langword="null"/> once done, or a word for why not.</summary>
internal interface INodeActors
{
    /// <summary>Has a receiver, on any node, handle a message.</summary>
    Task<string?> DeliverAsync(UnsentMessage message, CommandId command, CancellationToken cancellationToken);

    /// <summary>Has a sender on this node, started if need be, save that a message was handled.</summary>
    Task<string?> ForgetAsync(ActorPath sender, CommandId command);

    /// <summary>
    /// Tells a receiver, on any node, that a command it handled will not be given again. If that is lost, the receiver only
    /// remembers the command for longer than it needs to.
    /// </summary>
    void Finish(string kind, string key, CommandId command);

    /// <summary>Starts an actor of this node if it has unsent messages, which starting it sends.</summary>
    Task<string?> StartIfUnsentAsync(ActorPath actor);

    /// <summary>Starts every actor this node owns that has unsent messages.</summary>
    Task<string?> StartAllUnsentAsync(CancellationToken cancellationToken);
}
