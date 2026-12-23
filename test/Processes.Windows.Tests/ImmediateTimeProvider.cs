namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>Provides a <see cref="TimeProvider"/> whose timers fire immediately, and which records each wait.</summary>
/// <remarks>
/// <see cref="Task.Delay(TimeSpan, TimeProvider, CancellationToken)"/> throws for a canceled token before it creates
/// a timer, so cancellation works as it does with the system's provider. A zero delay creates no timer and is not
/// recorded.
/// </remarks>
internal sealed class ImmediateTimeProvider : TimeProvider
{
    /// <summary>Gets every wait requested from this provider, in order.</summary>
    internal List<TimeSpan> Waits { get; } = [];

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Waits.Add(dueTime);
        callback(state);

        return new FiredTimer();
    }

    /// <summary>Represents a timer that has already fired and does not fire again.</summary>
    private sealed class FiredTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
