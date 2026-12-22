namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for an actor that handles the replies to what it sent, and the diagnostics found on the way.</summary>
/// <param name="Namespace">The actor's namespace, empty for the global one.</param>
/// <param name="Name">The actor's name.</param>
/// <param name="Protocol">The actor's own protocol's fully qualified name.</param>
/// <param name="Methods">Its methods; none when one is wrong.</param>
/// <param name="Codecs">A codec for each type the requests and replies hold.</param>
/// <param name="Diagnostics">What is wrong with the methods.</param>
internal sealed record RepliesModel(
    string Namespace,
    string Name,
    string Protocol,
    EquatableArray<ReplyMethod> Methods,
    EquatableArray<WireCodec> Codecs,
    EquatableArray<DiagnosticInfo> Diagnostics);
