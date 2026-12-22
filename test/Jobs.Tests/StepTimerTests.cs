using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class StepTimerTests
{
    private static readonly TimeSpan SlowAfter = TimeSpan.FromSeconds(1);

    [Fact]
    public void ATimerMadeWithoutAContainerTimesStepsByTheClockItIsGiven()
    {
        var clock = new FakeTimeProvider();
        var log = new RecordingLogger();
        var timer = StepTimer.Create(clock);

        using (timer.Start("quote", log, SlowAfter))
        {
            clock.Advance(TimeSpan.FromMilliseconds(1250));
            timer.MarkCurrent("skills");
        }

        Assert.Equal("Steps of quote, 1250 ms: skills=1250 ms", Assert.Single(log.Entries).Message);
    }

    [Fact]
    public void TwoTimersMadeThisWayDoNotSeeEachOthersRuns()
    {
        var clock = new FakeTimeProvider();
        var log = new RecordingLogger();
        var first = StepTimer.Create(clock);
        var second = StepTimer.Create(clock);

        using (first.Start("first", log, SlowAfter))
        {
            using (second.Start("second", log, SlowAfter))
            {
                clock.Advance(SlowAfter);
                second.MarkCurrent("own");
            }

            first.MarkCurrent("own");
        }

        Assert.Equal(["Steps of second, 1000 ms: own=1000 ms", "Steps of first, 1000 ms: own=1000 ms"], log.Entries.Select(entry => entry.Message));
    }
}
