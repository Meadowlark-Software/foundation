namespace Meadowlark.Foundation.Actors;

/// <summary>A message read from outside the process, or what is wrong with it.</summary>
/// <typeparam name="TMessage">The protocol.</typeparam>
public closed record DecodeOutcome<TMessage>
{
    /// <summary>The message was read.</summary>
    /// <param name="Message">The message.</param>
    public sealed record Decoded(TMessage Message) : DecodeOutcome<TMessage>;

    /// <summary>It is not a message of the protocol, as this build knows it.</summary>
    /// <param name="Reason">What was expected and what was found.</param>
    public sealed record Malformed(string Reason) : DecodeOutcome<TMessage>;
}
