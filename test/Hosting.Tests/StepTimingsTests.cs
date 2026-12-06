using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class StepTimingsTests
{
    private static readonly TimeSpan SlowAfter = TimeSpan.FromSeconds(10);

    private readonly FakeTimeProvider _clock = new();
    private readonly RecordingLogger _log = new();
    private readonly AsyncLocalStepTimer _timer;

    public StepTimingsTests()
    {
        _timer = new AsyncLocalStepTimer(_clock);
    }

    [Fact]
    public void ASlowRunLogsOneLineNamingEachStepAndItsTimeAtInformation()
    {
        using (var timing = _timer.Start("OperationAnalysis", _log, SlowAfter))
        {
            _clock.Advance(TimeSpan.FromMilliseconds(812));
            timing.Mark("skills");
            _clock.Advance(TimeSpan.FromSeconds(9));
            timing.Mark("quotes", "cold");
            _clock.Advance(TimeSpan.FromMilliseconds(400));
        }

        var (level, message) = Assert.Single(_log.Entries);
        Assert.Equal(LogLevel.Information, level);
        Assert.Equal("Steps of OperationAnalysis, 10212 ms: skills=812 ms, quotes=9000 ms cold, rest=400 ms", message);
    }

    [Fact]
    public void AQuickRunLogsAtDebug()
    {
        using (var timing = _timer.Start("MarketJobsStatus", _log, SlowAfter))
        {
            _clock.Advance(TimeSpan.FromSeconds(10));
            timing.Mark("admin");
        }

        Assert.Equal(LogLevel.Debug, Assert.Single(_log.Entries).Level);
    }

    [Fact]
    public async Task ASectionStartedWithinARunListsItsStepsUnderItsNameInTheRunsLineAndIsNotLoggedByItself()
    {
        var inner = new RecordingLogger();
        using (var timing = _timer.Start("OperationGuide", _log, SlowAfter))
        {
            await Prepare(inner);
            timing.Mark("prepare");
            _clock.Advance(TimeSpan.FromSeconds(1));
            timing.Mark("rank");
        }

        Assert.Empty(inner.Entries);
        Assert.Equal(
            "Steps of OperationGuide, 4000 ms: prepare.skills=1000 ms, prepare.inputs.quotes=2000 ms warm, prepare.inputs=2000 ms, prepare=3000 ms, rank=1000 ms",
            Single(_log));
    }

    [Fact]
    public async Task ASectionStartedWithNoRunUnderWayIsARunOfItsOwn()
    {
        await Prepare(_log);

        Assert.Equal("Steps of prepare, 3000 ms: skills=1000 ms, inputs.quotes=2000 ms warm, inputs=2000 ms", Single(_log));
    }

    [Fact]
    public void AStepMarkedMoreThanOnceIsListedOnceWithItsTimesAddedUpHowManyAndItsNotes()
    {
        using (var timing = _timer.Start("MarketJobsStatus", _log, SlowAfter))
        {
            foreach (var note in new[] { "cold", "warm", "cold" })
            {
                _clock.Advance(TimeSpan.FromMilliseconds(100));
                timing.Mark("sweeps", note);
                _clock.Advance(TimeSpan.FromMilliseconds(50));
                timing.Mark("history");
            }
        }

        Assert.Equal("Steps of MarketJobsStatus, 450 ms: sweeps=300 ms x3 cold/warm, history=150 ms x3", Single(_log));
    }

    [Fact]
    public void MarkingWithNoRunUnderWayDoesNothing()
    {
        _timer.MarkCurrent("blueprint-prices");

        using (_timer.Start("ProductionRanking", _log, SlowAfter))
        {
            _clock.Advance(TimeSpan.FromMilliseconds(5));
            _timer.MarkCurrent("blueprint-prices", "2 chunks");
        }

        Assert.Equal("Steps of ProductionRanking, 5 ms: blueprint-prices=5 ms 2 chunks", Single(_log));
    }

    [Fact]
    public void ARunStartedAfterAnotherEndedIsARunOfItsOwn()
    {
        using (_timer.Start("first", _log, SlowAfter))
        {
            _clock.Advance(TimeSpan.FromMilliseconds(5));
        }

        using (_timer.Start("second", _log, SlowAfter))
        {
            _clock.Advance(TimeSpan.FromMilliseconds(7));
        }

        Assert.Equal(["Steps of first, 5 ms: rest=5 ms", "Steps of second, 7 ms: rest=7 ms"], _log.Entries.Select(entry => entry.Message));
    }

    [Fact]
    public async Task ARunListsTheStepsMarkedWithinItWithTheirSectionsTimesAndNotes()
    {
        using var run = _timer.Start("test", _log, SlowAfter);

        await Prepare(_log);
        _timer.MarkCurrent("rank", "2 setups");

        Assert.Equal(
            [
                new TimedStep("prepare.skills", TimeSpan.FromSeconds(1), null),
                new TimedStep("prepare.inputs.quotes", TimeSpan.FromSeconds(2), "warm"),
                new TimedStep("prepare.inputs", TimeSpan.FromSeconds(2), null),
                new TimedStep("rank", TimeSpan.FromSeconds(3), "2 setups"),
            ],
            run.Steps);
    }

    [Fact]
    public void AnEndedRunListsTheTimeAfterItsLastMarkAsRest()
    {
        var run = _timer.Start("test", _log, SlowAfter);
        _clock.Advance(TimeSpan.FromMilliseconds(5));
        run.Mark("only");
        _clock.Advance(TimeSpan.FromMilliseconds(7));

        run.Dispose();

        Assert.Equal(["only", "rest"], run.Steps.Select(step => step.Name));
        Assert.Equal(TimeSpan.FromMilliseconds(7), run.Steps[^1].Took);
    }

    [Fact]
    public void NothingIsLoggedAtALevelTheLoggerLeavesOut()
    {
        _log.Enabled = LogLevel.Information;

        using (_timer.Start("MarketJobsStatus", _log, SlowAfter))
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.Empty(_log.Entries);
    }

    private async Task Prepare(ILogger logger)
    {
        using var timing = _timer.Start("prepare", logger, SlowAfter);
        await Task.Yield();
        _clock.Advance(TimeSpan.FromSeconds(1));
        timing.Mark("skills");
        await Inputs(logger);
        timing.Mark("inputs");
    }

    private async Task Inputs(ILogger logger)
    {
        using var timing = _timer.Start("inputs", logger, SlowAfter);
        await Task.Yield();
        _clock.Advance(TimeSpan.FromSeconds(2));
        timing.Mark("quotes", "warm");
    }

    private static string Single(RecordingLogger log) => Assert.Single(log.Entries).Message;
}
