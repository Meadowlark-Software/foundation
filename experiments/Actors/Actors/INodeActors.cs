namespace Meadowlark.Foundation.Actors;

/// <summary>What delivering saved messages needs of a node. Each gives <see langword="null"/> once done, or a word for why not.</summary>
internal interface INodeActors
{
    /// <summary>Has a receiver, on any node, handle a message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="command">Which it is of its sender's.</param>
    /// <param name="failures">How many times its handler has failed.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>As the others, and the reply once done, if the message wants one.</returns>
    Task<(string? Reason, byte[]? Reply)> DeliverAsync(UnsentMessage message, CommandId command, int failures, CancellationToken cancellationToken);

    /// <summary>Has a sender on this node, started if need be, save that a message was handled, along with what it does on the reply.</summary>
    Task<string?> ForgetAsync(ActorPath sender, CommandId command, byte[]? reply = null);

    /// <summary>
    /// Tells a receiver, on any node, that a command it handled will not be given again. If that is lost, the receiver only
    /// remembers the command for longer than it needs to.
    /// </summary>
    void Finish(string kind, string key, CommandId command);

    /// <summary>Tells whoever runs this node that an actor keeps failing at something, which goes on being tried.</summary>
    void ReportStuck(string kind, string key, string problem);

    /// <summary>Starts an actor of this node if it has messages unsent, which starting it sends, or set aside, which that has it try.</summary>
    Task<string?> StartIfUnsentAsync(ActorPath actor);

    /// <summary>Starts every actor this node owns that has messages unsent or set aside.</summary>
    Task<string?> StartAllUnsentAsync(CancellationToken cancellationToken);
}
