using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Provides methods that run the passes and steps of an <see cref="IScheduledJob"/>, each in its own scope, and record the passes.</summary>
internal sealed class JobRunner<TJob>
    where TJob : IScheduledJob
{
    private readonly JobSchedule _schedule;
    private readonly IServiceScopeFactory _scopes;
    private readonly IJobRecorder _recorder;
    private readonly JobTelemetry _telemetry;
    private readonly TimeProvider _time;
    private readonly ILogger<JobRunner<TJob>> _logger;

    public JobRunner(
        JobRegistration<TJob> registration,
        IServiceScopeFactory scopes,
        IJobRecorder recorder,
        JobTelemetry telemetry,
        TimeProvider time,
        ILogger<JobRunner<TJob>> logger)
    {
        _schedule = registration.Schedule;
        _scopes = scopes;
        _recorder = recorder;
        _telemetry = telemetry;
        _time = time;
        _logger = logger;
    }

    /// <summary>Adds the job to the board.</summary>
    public void Register(bool enabled) => _recorder.Register(_schedule, enabled);

    /// <summary>Shows on the board why this process is not running the job, if it is not.</summary>
    public void StandsBy(JobStandby standby) => _recorder.StandsBy(_schedule.Name, standby);

    /// <summary>Runs one pass and returns the delay before the next.</summary>
    public async Task<TimeSpan> Pass(CancellationToken cancellationToken)
    {
        var started = _time.GetUtcNow();
        var clock = _time.GetTimestamp();
        // The trace starts only if the job does not delay the pass, and is still current while a failure is logged.
        JobTrace? trace = null;

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<TJob>();
            var hold = job.WaitBeforePass(started);
            if (hold > TimeSpan.Zero)
            {
                return hold;
            }

            trace = _telemetry.Start(_schedule.Name);
            _recorder.Began(_schedule.Name, started);
            var pass = await job.RunPassAsync(cancellationToken);
            var took = _time.GetElapsedTime(clock);
            _recorder.Passed(_schedule.Name, started, took, pass.Summary);
            _telemetry.Passed(_schedule.Name, took, succeeded: true);
            trace.Succeeded();

            return pass.WaitAfter(took);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // A failed pass must not stop the job.
            JobHostLog.PassFailed(_logger, exception, _schedule.Name);
            var took = _time.GetElapsedTime(clock);
            _recorder.Failed(_schedule.Name, started, took, $"{exception.GetType().Name}: {exception.Message}");
            _telemetry.Passed(_schedule.Name, took, succeeded: false);
            trace?.Failed(exception);

            return _schedule.RetryAfterFailure;
        }
        finally
        {
            trace?.Dispose();
        }
    }

    /// <summary>Runs the start or stop step, logging a failure instead of throwing it.</summary>
    public async Task Step(string step, Func<TJob, CancellationToken, Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            await run(scope.ServiceProvider.GetRequiredService<TJob>(), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            JobHostLog.StepFailed(_logger, exception, step, _schedule.Name);
        }
    }
}
