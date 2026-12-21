namespace Meadowlark.Foundation.Jobs;

// Static because it only makes timers; it holds no state.

/// <summary>Provides a way to make an <see cref="IStepTimer"/> outside a container, such as in a unit test.</summary>
public static class StepTimer
{
    /// <summary>Creates a step timer that reads the time from <paramref name="time"/>.</summary>
    /// <param name="time">The clock the steps are timed by, such as a <c>FakeTimeProvider</c> in a test.</param>
    /// <returns>A new timer, with no run under way.</returns>
    /// <remarks>
    /// <c>AddJobsServices</c> registers one timer for the process; use this only where there is no container, such as to
    /// pass a timer to the class a unit test checks. Runs on two timers do not see each other.
    /// </remarks>
    public static IStepTimer Create(TimeProvider time) => new AsyncLocalStepTimer(time);
}
