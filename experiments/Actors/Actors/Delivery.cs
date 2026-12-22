namespace Meadowlark.Foundation.Actors;

/// <summary>A message that is confirmed once handled, as its actor's mailbox holds it.</summary>
/// <param name="Command">Which durable command it is, if one.</param>
internal sealed record Delivery(CommandId? Command)
{
    /// <summary>Gets how many times the actor has failed to handle it, as far as its sender knows.</summary>
    public int Failures { get; init; }

    /// <summary>Gets the message as it came, or <see langword="null"/> if it did not cross as JSON.</summary>
    public byte[]? Json { get; init; }

    /// <summary>Gets how its reply is written, or <see langword="null"/> when its sender wants none.</summary>
    public IWireReply? Wanted { get; init; }

    /// <summary>Gets or sets the reply its sender wants, there once the message is handled.</summary>
    public byte[]? Reply { get; set; }
}
