using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A clock that can jump ahead just before a long timer starts, by when whoever starts it has read the time.</summary>
internal sealed class JumpingClock : FakeTimeProvider
{
    private int _jumps;

    public JumpingClock()
        : base(DateTimeOffset.UnixEpoch.AddYears(60))
    {
    }

    public bool HasJumped => Volatile.Read(ref _jumps) == 2;

    public void JumpBeforeNextLongTimer() => Volatile.Write(ref _jumps, 1);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime > TimeSpan.FromMinutes(30) && Interlocked.CompareExchange(ref _jumps, 2, 1) == 1)
        {
            Advance(TimeSpan.FromHours(2));
        }

        return base.CreateTimer(callback, state, dueTime, period);
    }
}
