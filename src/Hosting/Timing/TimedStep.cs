namespace Meadowlark.Foundation.Hosting.Timing;

/// <summary>One step of a timed run: its name, prefixed by its sections, how long it took, and a word on how it went.</summary>
public sealed record TimedStep(string Name, TimeSpan Took, string? Note);
