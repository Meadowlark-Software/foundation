namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>A recorded shape that what is built now could not read.</summary>
/// <param name="Line">The index of the line that recorded the kind or state.</param>
/// <param name="Text">What is wrong, and what to do.</param>
internal sealed record ShapeProblem(int Line, string Text);
