namespace Meadowlark.Foundation.Actors;

/// <summary>A message or key read from outside the process, or what is wrong with it.</summary>
/// <typeparam name="TMessage">The protocol, or the type of the key.</typeparam>
public closed record DecodeOutcome<TMessage>
{
    /// <summary>It was read.</summary>
    /// <param name="Message">The message or key.</param>
    public sealed record Decoded(TMessage Message) : DecodeOutcome<TMessage>;

    /// <summary>It is not one, as this build knows them.</summary>
    /// <param name="Reason">What was expected and what was found.</param>
    public sealed record Malformed(string Reason) : DecodeOutcome<TMessage>;
}
