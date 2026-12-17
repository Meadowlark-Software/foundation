namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents one step of a timed run.</summary>
/// <param name="Name">The step's name, prefixed by its sections, such as <c>inputs.quotes</c>.</param>
/// <param name="Took">The step's duration.</param>
/// <param name="Note">The note the step was marked with, or <see langword="null"/>.</param>
public sealed record TimedStep(string Name, TimeSpan Took, string? Note);
