using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class JobHostPassTests
{
    private const string DatabaseDown = "database down";

    private static readonly DateTimeOffset Start = new(2026, 11, 10, 17, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private readonly InMemoryJobRecorder _board = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task APassIsRecordedOnTheBoardWithItsSummary()
    {
        var job = new TestJob { Next = JobPass.After(TimeSpan.FromMinutes(5), "3 done") };
        var host = Host(job);

        var wait = await host.Pass(Token);

        Assert.Equal(TimeSpan.FromMinutes(5), wait);
        var status = Assert.Single(_board.Snapshot());
        Assert.Equal(1, status.Passes);
        Assert.True(status.LastSucceeded);
        Assert.Equal("3 done", status.LastSummary);
        Assert.Equal(Start, status.LastStarted);
        Assert.False(status.Running);
    }

    [Fact]
    public async Task APassTheJobHoldsOffIsNotRunOrRecordedAndWaitsAsLongAsTheJobSays()
    {
        var job = new TestJob { Hold = TimeSpan.FromMinutes(14) };
        var host = Host(job);

        var wait = await host.Pass(Token);

        Assert.Equal(0, job.Passes);
        Assert.Equal(TimeSpan.FromMinutes(14), wait);
        Assert.Equal(0, Assert.Single(_board.Snapshot()).Passes);
    }

    [Fact]
    public async Task AFailedPassIsRecordedAndFollowedAfterTheJobsWait()
    {
        var job = new TestJob { Failure = new InvalidOperationException(DatabaseDown) };
        var host = Host(job);

        var wait = await host.Pass(Token);

        Assert.Equal(TestJob.Schedule.RetryAfterFailure, wait);
        var status = Assert.Single(_board.Snapshot());
        Assert.Equal(1, status.Failures);
        Assert.False(status.LastSucceeded);
        Assert.Equal($"InvalidOperationException: {DatabaseDown}", status.LastError);
        Assert.Equal(Start, status.LastFailed);
    }

    [Fact]
    public async Task AFailureStaysOnTheBoardAfterALaterPassWorks()
    {
        var job = new TestJob { Failure = new InvalidOperationException(DatabaseDown) };
        var host = Host(job);
        await host.Pass(Token);

        job.Failure = null;
        await host.Pass(Token);

        var status = Assert.Single(_board.Snapshot());
        Assert.True(status.LastSucceeded);
        Assert.Equal($"InvalidOperationException: {DatabaseDown}", status.LastError);
        Assert.Equal((1, 1), (status.Passes, status.Failures));
    }

    [Fact]
    public async Task APassTimesItselfWithTheInjectedClock()
    {
        var job = new SlowJob(_time, TimeSpan.FromMinutes(3));
        var host = new JobHost<SlowJob>(new(SlowJob.Schedule), new TestScopes(job), _board, _time, NullLogger<JobHost<SlowJob>>.Instance, Options.Create(new JobSettings()));
        _board.Register(SlowJob.Schedule, true);

        var wait = await host.Pass(Token);

        Assert.Equal(TimeSpan.FromMinutes(7), wait);
        Assert.Equal(TimeSpan.FromMinutes(3), Assert.Single(_board.Snapshot()).LastTook);
    }

    [Fact]
    public async Task StoppingIsNotSwallowed()
    {
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();
        var job = new TestJob { Failure = new OperationCanceledException(cancel.Token) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Host(job).Pass(cancel.Token));
    }

    [Fact]
    public async Task EachPassResolvesTheJobFromAScopeOfItsOwnAndDisposesIt()
    {
        var scopes = new TestScopes(new TestJob());
        var host = new JobHost<TestJob>(new(TestJob.Schedule), scopes, _board, _time, NullLogger<JobHost<TestJob>>.Instance, Options.Create(new JobSettings()));

        await host.Pass(Token);
        await host.Pass(Token);

        Assert.Equal((2, 2), (scopes.Created, scopes.Disposed));
    }

    private JobHost<TestJob> Host(TestJob job)
    {
        _board.Register(TestJob.Schedule, true);
        return new JobHost<TestJob>(new(TestJob.Schedule), new TestScopes(job), _board, _time, NullLogger<JobHost<TestJob>>.Instance, Options.Create(new JobSettings()));
    }

    /// <summary>A job whose pass takes a set time on the fake clock, and asks for the next ten minutes after it began.</summary>
    internal sealed class SlowJob : IScheduledJob
    {
        private readonly FakeTimeProvider _time;
        private readonly TimeSpan _takes;

        public SlowJob(FakeTimeProvider time, TimeSpan takes)
        {
            _time = time;
            _takes = takes;
        }

        public static readonly JobSchedule Schedule = new()
        {
            Name = "slow",
            Description = "A job whose pass takes a while.",
            RetryAfterFailure = TimeSpan.Zero,
        };

        public Task<JobPass> RunPassAsync(CancellationToken cancellationToken)
        {
            _time.Advance(_takes);
            return Task.FromResult(JobPass.Every(TimeSpan.FromMinutes(10)));
        }
    }
}
