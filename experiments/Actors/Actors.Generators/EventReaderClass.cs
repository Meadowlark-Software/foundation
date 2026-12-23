namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for an actor that reads events.</summary>
/// <param name="Event">The union of events.</param>
/// <param name="About">What an event is about.</param>
/// <param name="Key">The type of the actor's own key.</param>
/// <param name="KeysTakeInfo">Whether its <c>KeysOf</c> takes an <c>EventInfo</c> after the event.</param>
/// <param name="Handler">What handles the events.</param>
internal sealed record EventReaderClass(string Event, string About, string Key, bool KeysTakeInfo, Handler Handler)
{
    /// <summary>Gets the expression that makes the actor's kind, if it is a reaction with no protocol to have one.</summary>
    public string? Kind { get; init; }

    /// <summary>Gets a value indicating whether that kind can be used outside its assembly.</summary>
    public bool IsPublic { get; init; }
}
