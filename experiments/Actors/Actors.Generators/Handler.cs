namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A <c>Handle</c> method for one case of the protocol.</summary>
/// <param name="Case">The case's fully qualified name, with <c>global::</c>.</param>
/// <param name="TakesContext">Whether it takes the actor's context after the message.</param>
/// <param name="IsAsync">Whether it returns a <c>ValueTask</c> rather than <c>void</c>.</param>
internal sealed record Handler(string Case, bool TakesContext, bool IsAsync);
