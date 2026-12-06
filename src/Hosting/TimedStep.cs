namespace Meadowlark.Foundation.Hosting;

/// <summary>One step of a timed run, as <see cref="StepTimings.Steps"/> lists it.</summary>
/// <param name="Name">The step's name, prefixed by the sections it is in and a dot each: <c>inputs.quotes</c>.</param>
/// <param name="Took">The time since the mark before it in the same section, or since the section started.</param>
/// <param name="Note">The word on how the step went that it was marked with, if any, such as "cold".</param>
public sealed record TimedStep(string Name, TimeSpan Took, string? Note);
