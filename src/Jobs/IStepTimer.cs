using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Provides timing of a run's steps, logged as one line when the run ends.</summary>
/// <remarks>
/// The current run follows the async flow, so code deep in a call can mark steps without being passed the run. A run is
/// logged at Information when it is slow, and at Debug otherwise.
/// </remarks>
public interface IStepTimer
{
    /// <summary>Starts a run, or a section of the current run if one is under way in this async flow.</summary>
    /// <param name="name">The name of the run or section. A section's steps are logged as <c>name.step</c>.</param>
    /// <param name="logger">The logger the run is written to when it is disposed.</param>
    /// <param name="slowAfter">The duration after which the run is logged at Information instead of Debug.</param>
    /// <returns>The run or section, which ends when disposed. A section is not logged on its own.</returns>
    StepTimings Start(string name, ILogger logger, TimeSpan slowAfter);

    /// <summary>Ends a step of the current run or section, if one is under way in this async flow.</summary>
    /// <param name="stepName">The step's name within its section.</param>
    /// <param name="note">A short note on the step, such as <c>cold</c> for a cache miss, or <see langword="null"/>.</param>
    void MarkCurrent(string stepName, string? note = null);
}
