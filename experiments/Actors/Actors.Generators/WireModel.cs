namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for a wire protocol, and the diagnostics found on the way.</summary>
/// <param name="Helpers">The methods its addresses get, and its names.</param>
/// <param name="Kind">The kind's name.</param>
/// <param name="Codecs">A codec for each type its messages hold, the union's own first; empty when one cannot cross.</param>
/// <param name="Diagnostics">What cannot cross.</param>
internal sealed record WireModel(
    ActorHelpers Helpers, string Kind, EquatableArray<WireCodec> Codecs, EquatableArray<DiagnosticInfo> Diagnostics);
