namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for an actor that keeps its state, and the diagnostics found on the way.</summary>
/// <param name="Namespace">The actor's namespace, empty for the global one.</param>
/// <param name="Name">The actor's name.</param>
/// <param name="State">The state's fully qualified type.</param>
/// <param name="Wire">The expression for how the state is written.</param>
/// <param name="Codecs">A codec for each type the state holds.</param>
/// <param name="Shapes">The lines that record its shape, or <see langword="null"/> when there are diagnostics.</param>
/// <param name="Diagnostics">What cannot be saved; nothing is written if there is any.</param>
internal sealed record StateModel(
    string Namespace,
    string Name,
    string State,
    string Wire,
    EquatableArray<WireCodec> Codecs,
    EquatableArray<string>? Shapes,
    EquatableArray<DiagnosticInfo> Diagnostics);
