using Meadowlark.Foundation.Hosting.Jobs;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobHostLifecycleTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly TimerWatchingTimeProvider _time = new();
    private readonly InMemoryJobBoard _board = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AJobThatIsSwitchedOffIsShownSoAndNeverRuns()
    {
        var job = new TestJob { Enabled = false };

        await RunUntilDone(Host(job));

        Assert.Equal((0, 0, 0), (job.Passes, job.Starts, job.Stops));
        Assert.False(Assert.Single(_board.Snapshot()).Enabled);
    }

    [Fact]
    public async Task AJobTheSettingsSwitchOffIsShownSoAndNeverRuns()
    {
        var job = new TestJob();

        await RunUntilDone(Host(job, new JobSettings { Off = [TestJob.JobName] }));

        Assert.Equal((0, 0, 0), (job.Passes, job.Starts, job.Stops));
        Assert.False(Assert.Single(_board.Snapshot()).Enabled);
    }

    [Fact]
    public async Task AnotherJobSwitchedOffLeavesThisOneOn()
    {
        var job = new TestJob();
        var host = Host(job, new JobSettings { Off = ["other"] });

        await host.StartAsync(Token);
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);

        Assert.True(Assert.Single(_board.Snapshot()).Enabled);
    }

    [Fact]
    public async Task TheStartStepRunsOnceBeforeThePassesAndTheStopStepOnTheWayOut()
    {
        var job = new TestJob();
        var host = Host(job);

        await host.StartAsync(Token);
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);

        Assert.Equal((1, 1), (job.Starts, job.Stops));
        Assert.Equal(["start", "pass", "stop"], job.Steps);
    }

    [Fact]
    public async Task TheStopStepIsGivenTheHostsShutdownToken()
    {
        var job = new TestJob();
        var host = Host(job);
        using var shutdown = new CancellationTokenSource();

        await host.StartAsync(Token);
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(shutdown.Token);

        Assert.Equal(shutdown.Token, job.StopToken);
    }

    [Fact]
    public async Task AStartStepThatFailsDoesNotStopTheJob()
    {
        var job = new TestJob { StartFailure = new InvalidOperationException("database down") };
        var host = Host(job);

        await host.StartAsync(Token);
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);

        Assert.Equal(1, job.Starts);
    }

    [Fact]
    public async Task APassThatAsksAgainIsFollowedAtOnce()
    {
        var job = new TestJob { Next = JobPass.Again() };
        var host = Host(job);

        await host.StartAsync(Token);
        await job.Passed(5).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);

        Assert.True(job.Passes >= 5);
    }

    [Fact]
    public async Task TheFirstPassComesWhenTheStartDelayHasPassedOnTheInjectedClock()
    {
        var job = new TestJob { StartDelay = TimeSpan.FromHours(1) };
        var host = Host(job);

        await host.StartAsync(Token);
        await _time.TimerCreated.WaitAsync(Patience, TimeProvider.System, Token);
        _time.Advance(TimeSpan.FromMinutes(59));
        Assert.Equal(0, job.Passes);

        _time.Advance(TimeSpan.FromMinutes(1));
        await job.Passed(1).WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);

        Assert.Equal(1, job.Starts);
    }

    private JobHost<TestJob> Host(TestJob job, JobSettings? settings = null) =>
        new(job, new TestScopes(), _board, _time, NullLogger<JobHost<TestJob>>.Instance, Options.Create(settings ?? new JobSettings()));

    private static async Task RunUntilDone(JobHost<TestJob> host)
    {
        await host.StartAsync(Token);
        // StartAsync has started ExecuteAsync, so its task is set.
        await host.ExecuteTask!.WaitAsync(Patience, TimeProvider.System, Token);
        await host.StopAsync(Token);
    }
}
