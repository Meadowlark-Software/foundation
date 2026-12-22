namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A <c>Handle</c> method for one case of the protocol.</summary>
/// <param name="Case">The case's fully qualified name, with <c>global::</c>.</param>
/// <param name="Extras">What it takes after the message, in order: whether each is the reply channel, or else the context.</param>
/// <param name="IsAsync">Whether it returns a <c>ValueTask</c>.</param>
/// <param name="ReturnsReply">Whether it returns the reply, in that task if it is async.</param>
internal sealed record Handler(string Case, EquatableArray<bool> Extras, bool IsAsync, bool ReturnsReply);
