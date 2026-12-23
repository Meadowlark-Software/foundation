using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>A timer an actor started, which says when it will not tick again.</summary>
internal sealed class ActorTimer : ITimer
{
    private readonly Action<ActorTimer> _ended;
    private ITimer? _timer;

    public ActorTimer(Action<ActorTimer> ended)
    {
        _ended = ended;
    }

    public void Start(TimeProvider time, Action tick, TimeSpan delay, TimeSpan? period)
    {
        // Made not to tick until it is kept, as one with no delay could otherwise tick first.
        _timer = time.CreateTimer(
            _ =>
            {
                // A timer may tick for long, so its ticks are no part of the trace that started it.
                Activity.Current = null;
                tick();
                if (period is null)
                {
                    Dispose();
                }
            },
            null,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
        _timer.Change(delay, period ?? Timeout.InfiniteTimeSpan);
    }

    /// <returns><see langword="false"/> once a timer with no period has ticked, as it is then disposed.</returns>
    public bool Change(TimeSpan dueTime, TimeSpan period) => _timer?.Change(dueTime, period) ?? false;

    public void Dispose()
    {
        _timer?.Dispose();
        _ended(this);
    }

    public ValueTask DisposeAsync()
    {
        _ended(this);
        return _timer?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}
