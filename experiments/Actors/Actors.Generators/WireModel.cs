namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for a wire protocol, and the diagnostics found on the way.</summary>
/// <param name="Helpers">The methods its addresses get, and its names.</param>
/// <param name="Kind">The kind's name.</param>
/// <param name="Key">How its keys are written, and the type of them.</param>
/// <param name="Codecs">A codec for each type its messages hold, the union's own first; empty when one cannot cross.</param>
/// <param name="Shapes">The lines that record its shape, or <see langword="null"/> when there are diagnostics.</param>
/// <param name="Requests">Its messages that have a reply.</param>
/// <param name="Diagnostics">What cannot cross.</param>
internal sealed record WireModel(
    ActorHelpers Helpers,
    string Kind,
    WireType Key,
    EquatableArray<WireCodec> Codecs,
    EquatableArray<string>? Shapes,
    EquatableArray<WireRequest> Requests,
    EquatableArray<DiagnosticInfo> Diagnostics)
{
    /// <summary>Gets a value indicating whether it is a stream's events, and no actor's messages.</summary>
    public bool IsStream { get; init; }

    /// <summary>Gets the name of the stream whose events are among an actor's messages, if any are.</summary>
    public string? Holds { get; init; }
}
