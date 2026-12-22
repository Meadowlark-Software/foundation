namespace Meadowlark.Foundation.Actors;

/// <summary>What one process calls itself among the others.</summary>
public sealed record ActorNodeOptions
{
    /// <summary>Gets the node's name, which no other running process may have: letters, digits and hyphens.</summary>
    public required string Name { get; init; }

    /// <summary>Gets how long an ask or delivery to another node waits when the caller does not say.</summary>
    public TimeSpan ReplyTimeout { get; init; } = TimeSpan.FromSeconds(5);
}
