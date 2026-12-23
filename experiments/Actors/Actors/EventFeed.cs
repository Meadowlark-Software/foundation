namespace Meadowlark.Foundation.Actors;

/// <summary>Represents the events that a projection's or reaction's kind is given.</summary>
/// <param name="Kind">The name of the kind.</param>
/// <param name="Reads">Which events they are.</param>
/// <param name="KeysOf">Finds the keys of the actors an event is for, each once. It throws when the event cannot be read.</param>
/// <param name="Give">Gives an event to the actor of a key.</param>
internal sealed record EventFeed(
    string Kind,
    EventReading Reads,
    Func<GivenEvent, IReadOnlyList<string>> KeysOf,
    Func<string, GivenEvent, CommandId, CancellationToken, ValueTask<DeliveryOutcome>> Give)
{
    public string Stream => Reads.Stream;
}
