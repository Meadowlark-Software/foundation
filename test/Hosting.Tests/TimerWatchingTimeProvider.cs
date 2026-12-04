using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>
/// A fake clock that says when a timer is created, so a test advances it only once the code under test is waiting:
/// a background service starts its work on the thread pool, so it may not have reached its delay when started.
/// </summary>
internal sealed class TimerWatchingTimeProvider : FakeTimeProvider
{
    private readonly TaskCompletionSource _timerCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task TimerCreated => _timerCreated.Task;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        _timerCreated.TrySetResult();
        return timer;
    }
}
