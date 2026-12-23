namespace Meadowlark.Foundation.Jobs;

// Static because it only creates timers and holds no state.

/// <summary>Provides a method that creates an <see cref="IStepTimer"/> outside a container, such as in a unit test.</summary>
public static class StepTimer
{
    /// <summary>Creates a step timer that reads the time from <paramref name="time"/>.</summary>
    /// <param name="time">The time provider that times the steps, such as a <c>FakeTimeProvider</c> in a test.</param>
    /// <returns>A new timer, with no run under way.</returns>
    /// <remarks>
    /// <c>AddJobsServices</c> registers one timer for the process, so use this method only where there is no container, such
    /// as in a unit test. Runs on two timers do not see each other.
    /// </remarks>
    public static IStepTimer Create(TimeProvider time) => new AsyncLocalStepTimer(time);
}
