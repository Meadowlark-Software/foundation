using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>A message an actor is to be given later, saved with its state until it has handled it.</summary>
/// <param name="Command">Which reminder it is.</param>
/// <param name="Due">When it is to be given, by the wall clock.</param>
/// <param name="Json">The message.</param>
internal sealed record Reminder(CommandId Command, DateTimeOffset Due, byte[] Json)
{
    /// <summary>Gets the span of the handler that set it, if it is traced.</summary>
    public string? Trace { get; init; } = Activity.Current?.Id;
}
