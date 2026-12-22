using System.Diagnostics;
using Meadowlark.Foundation.Jobs.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class JobTelemetryTests : IDisposable
{
    private const string SourceDown = "the source is down";
    private const string Outcome = "outcome";

    private readonly JobTelemetry _telemetry = new();
    private readonly RecordedSpans _spans;

    public JobTelemetryTests()
    {
        _spans = new RecordedSpans(_telemetry.Source);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _spans.Dispose();
        _telemetry.Dispose();
    }

    [Fact]
    public async Task APassIsASpanNamedForItsJob()
    {
        await Runner(new TestJob()).Pass(Token);

        var span = Assert.Single(_spans.Ended);
        Assert.Equal($"job {TestJob.JobName}", span.DisplayName);
        Assert.Equal((TestJob.JobName, "succeeded"), (span.GetTagItem("job"), span.GetTagItem(Outcome)));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    // Without a span around the pass, each database command it runs would be a separate trace.
    [Fact]
    public async Task WhatThePassTracesIsWithinItsSpan()
    {
        var job = new TracedJob();
        var runner = new JobRunner<TracedJob>(
            new(TestJob.Schedule), new TestScopes(job), Board(), _telemetry, TimeProvider.System, NullLogger<JobRunner<TracedJob>>.Instance);

        await runner.Pass(Token);

        Assert.Same(Assert.Single(_spans.Ended), job.Within);
        Assert.Null(Activity.Current);
    }

    [Fact]
    public async Task AFailedPassIsASpanWithTheError()
    {
        await Runner(new TestJob { Failure = new InvalidOperationException(SourceDown) }).Pass(Token);

        var span = Assert.Single(_spans.Ended);
        Assert.Equal("failed", span.GetTagItem(Outcome));
        Assert.Equal((ActivityStatusCode.Error, SourceDown), (span.Status, span.StatusDescription));
        Assert.Equal("exception", Assert.Single(span.Events).Name);
    }

    [Fact]
    public async Task APassTheJobHoldsOffIsNoSpan()
    {
        await Runner(new TestJob { Hold = TimeSpan.FromMinutes(14) }).Pass(Token);

        Assert.Empty(_spans.Ended);
    }

    [Fact]
    public async Task APassCutShortAsTheHostStopsHasNoOutcome()
    {
        using var stopping = new CancellationTokenSource();
        await stopping.CancelAsync();
        var runner = Runner(new TestJob { Failure = new OperationCanceledException(stopping.Token) });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.Pass(stopping.Token));

        var span = Assert.Single(_spans.Ended);
        Assert.Null(span.GetTagItem(Outcome));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public async Task ARunOnceJobIsASpanThatEndsBeforeTheHostIsStopped()
    {
        var endedBeforeStopping = 0;
        var lifetime = Substitute.For<IHostApplicationLifetime>();
        lifetime.When(host => host.StopApplication()).Do(_ => endedBeforeStopping = _spans.Ended.Count);

        await RunOnce(new RunOnceHostTests.Job(), lifetime);

        var span = Assert.Single(_spans.Ended);
        Assert.Equal(("job Job", "succeeded"), (span.DisplayName, span.GetTagItem(Outcome)));
        Assert.Equal(1, endedBeforeStopping);
    }

    [Fact]
    public async Task AFailedRunOnceJobIsASpanWithTheError()
    {
        var job = new RunOnceHostTests.Job { Failure = new InvalidOperationException(SourceDown) };

        await Assert.ThrowsAsync<InvalidOperationException>(() => RunOnce(job, Substitute.For<IHostApplicationLifetime>()));

        var span = Assert.Single(_spans.Ended);
        Assert.Equal("failed", span.GetTagItem(Outcome));
        Assert.Equal((ActivityStatusCode.Error, SourceDown), (span.Status, span.StatusDescription));
    }

    [Fact]
    public void AHostWithOnlyARunOnceJobCanMakeIt()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.ConfigureContainer(new DefaultServiceProviderFactory(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true }));
        builder.AddRunOnceJob<RunOnceHostTests.Job>();

        using var host = builder.Build();

        Assert.IsType<RunOnceHost<RunOnceHostTests.Job>>(Assert.Single(host.Services.GetServices<IHostedService>()));
    }

    private static InMemoryJobRecorder Board()
    {
        var board = new InMemoryJobRecorder();
        board.Register(TestJob.Schedule, true);
        return board;
    }

    private JobRunner<TestJob> Runner(TestJob job) =>
        new(new(TestJob.Schedule), new TestScopes(job), Board(), _telemetry, TimeProvider.System, NullLogger<JobRunner<TestJob>>.Instance);

    private async Task RunOnce(RunOnceHostTests.Job job, IHostApplicationLifetime lifetime)
    {
        using var host = new RunOnceHost<RunOnceHostTests.Job>(new TestScopes(job), lifetime, _telemetry);
        await host.StartAsync(Token);
        // StartAsync has started ExecuteAsync, so its task is set.
        await host.ExecuteTask!.WaitAsync(Token);
    }

    private sealed class TracedJob : IScheduledJob
    {
        public Activity? Within { get; private set; }

        public Task<JobPass> RunPassAsync(CancellationToken cancellationToken)
        {
            Within = Activity.Current;
            return Task.FromResult(JobPass.Again());
        }
    }
}
