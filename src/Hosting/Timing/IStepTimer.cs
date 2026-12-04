using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Hosting.Timing;

/// <summary>
/// Times the steps of a run and logs them as one line when it ends: at Information when the run took longer than it
/// may, else at Debug. What is under way follows the async flow, so a service deep in the call marks its steps without
/// being handed anything.
/// </summary>
public interface IStepTimer
{
    /// <summary>
    /// Starts a run named <paramref name="name"/>, or, with a run under way in this flow, a section of that name within
    /// it, whose steps the run's line lists as <c>name.step</c>. The run is logged to <paramref name="logger"/> when it
    /// is disposed, at Information when it took longer than <paramref name="slowAfter"/>; a section is not logged by itself.
    /// </summary>
    StepTimings Start(string name, ILogger logger, TimeSpan slowAfter);

    /// <summary>Marks a step of the run or section under way in this flow, if there is one; nothing otherwise.</summary>
    /// <param name="stepName">The step's name within its section.</param>
    /// <param name="note">A word on how the step went, such as "cold" for a cache that had to be read.</param>
    void MarkCurrent(string stepName, string? note = null);
}
