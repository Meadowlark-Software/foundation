namespace Meadowlark.Foundation.Processes.Windows.Tests;

/// <summary>
/// A <see cref="TimeProvider"/> whose timers fire as soon as they are made, and which remembers each wait it was asked
/// for.
/// </summary>
/// <remarks>
/// <see cref="Task.Delay(TimeSpan, TimeProvider, CancellationToken)"/> throws for a cancelled token before it makes a
/// timer, so cancellation stays as real as it is with the system's provider. A zero delay makes no timer and is not
/// recorded.
/// </remarks>
internal sealed class ImmediateTimeProvider : TimeProvider
{
    /// <summary>Every wait this provider was asked for, in order.</summary>
    internal List<TimeSpan> Waits { get; } = [];

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Waits.Add(dueTime);
        callback(state);

        return new FiredTimer();
    }

    /// <summary>A timer that has already fired and will not fire again.</summary>
    private sealed class FiredTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;

        public void Dispose()
        {
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
