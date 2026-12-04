namespace Meadowlark.Foundation.Hosting.Tests;

/// <summary>Two hosts sharing a lock, standing in for two processes of one service.</summary>
public sealed class JobHostLockTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(20);

    private readonly TimerWatchingTimeProvider _time = new();
    private readonly TestJobLock _lock = new();
    private readonly InMemoryJobRecorder _firstBoard = new();
    private readonly InMemoryJobRecorder _secondBoard = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OnlyTheProcessThatHoldsTheJobRunsItAndTheOtherShowsItStandsBy()
    {
        var (first, second) = (new TestJob(), new TestJob());
        var firstHost = TestHosts.Host(first, _firstBoard, _time, _lock);
        var secondHost = TestHosts.Host(second, _secondBoard, _time, _lock);

        await firstHost.StartAsync(Token);
        await first.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await secondHost.StartAsync(Token);
        await _lock.Attempted(2).WaitAsync(Patience, TimeProvider.System, Token);
        await secondHost.StopAsync(Token);
        await firstHost.StopAsync(Token);

        Assert.Equal((1, 1, 1), (first.Starts, first.Passes, first.Stops));
        Assert.Equal((0, 0, 0), (second.Starts, second.Passes, second.Stops));
        Assert.False(Assert.Single(_firstBoard.Snapshot()).HeldElsewhere);
        Assert.True(Assert.Single(_secondBoard.Snapshot()).HeldElsewhere);
    }

    [Fact]
    public async Task AProcessStandingByTakesTheJobOverWhenTheHolderStops()
    {
        var (first, second) = (new TestJob(), new TestJob());
        var firstHost = TestHosts.Host(first, _firstBoard, _time, _lock);
        var secondHost = TestHosts.Host(second, _secondBoard, _time, _lock);
        await firstHost.StartAsync(Token);
        await first.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await secondHost.StartAsync(Token);
        await _lock.Attempted(2).WaitAsync(Patience, TimeProvider.System, Token);

        await firstHost.StopAsync(Token);
        await AdvanceUntil(second.Passed(1), TestJob.Schedule.RetryWhileHeldElsewhere);
        await secondHost.StopAsync(Token);

        Assert.Equal(2, _lock.Released); // Each let go when it stopped.
        Assert.Equal(["start", "pass", "stop"], second.Steps);
        Assert.False(Assert.Single(_secondBoard.Snapshot()).HeldElsewhere);
    }

    [Fact]
    public async Task AProcessThatLosesItsHoldStopsRunningTheJobAndStandsBy()
    {
        var job = new TestJob();
        var host = TestHosts.Host(job, _firstBoard, _time, _lock);
        await host.StartAsync(Token);
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);

        _lock.TakeAway(TestJob.JobName);
        await AdvanceUntil(_lock.Attempted(2), TimeSpan.FromHours(1));
        await host.StopAsync(Token);

        Assert.Equal(["start", "pass"], job.Steps);
        Assert.True(Assert.Single(_firstBoard.Snapshot()).HeldElsewhere);
    }

    [Fact]
    public async Task ALockThatFailsIsTriedAgainAndTheJobWaitsMeanwhile()
    {
        var job = new TestJob();
        var host = TestHosts.Host(job, _firstBoard, _time, _lock);
        _lock.Failing = true;

        await host.StartAsync(Token);
        await _lock.Attempted(1).WaitAsync(Patience, TimeProvider.System, Token);
        Assert.Equal(0, job.Starts);

        _lock.Failing = false;
        await AdvanceUntil(job.Passed(1), TestJob.Schedule.RetryWhileHeldElsewhere);
        await host.StopAsync(Token);

        Assert.Equal(1, job.Starts);
    }

    [Fact]
    public async Task StoppingRunsTheStopStepBeforeLettingTheJobGo()
    {
        var job = new TestJob();
        var host = TestHosts.Host(job, _firstBoard, _time, _lock);

        await host.StartAsync(Token);
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);

        Assert.Equal((1, 1), (job.Stops, _lock.Released));
    }

    // The host waits on the fake clock from the thread pool, so the clock moves on in steps until the work is done.
    private async Task AdvanceUntil(Task done, TimeSpan step)
    {
        var deadline = TimeProvider.System.GetTimestamp();
        while (!done.IsCompleted)
        {
            Assert.True(TimeProvider.System.GetElapsedTime(deadline) < Patience, "The work was not done in time.");
            _time.Advance(step);
            await Task.WhenAny(done, Task.Delay(Tick, TimeProvider.System, Token));
        }

        await done;
    }
}
