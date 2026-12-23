namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Where durable commands for a kind of actor come from.</summary>
public sealed record CommandInboxOptions
{
    /// <summary>Gets the JetStream stream that holds them, which must exist.</summary>
    public required string Stream { get; init; }

    /// <summary>Gets what each command's subject starts with; the actor's key follows, as in <c>bank.accounts.42</c>.</summary>
    public required string SubjectPrefix { get; init; }

    /// <summary>Gets the durable consumer's name. Nodes that share it share the commands.</summary>
    public required string Consumer { get; init; }

    /// <summary>Gets how long an actor may take to handle a command before it is sent again.</summary>
    public TimeSpan HandleTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Gets how long to wait before a command that was not handled is sent again.</summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Gets how many times a command is tried. One given up on stays in the stream.</summary>
    public int MaxAttempts { get; init; } = 5;
}
