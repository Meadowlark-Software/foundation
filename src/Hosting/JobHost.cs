using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting;

/// <summary>Runs one <see cref="IScheduledJob"/> in the host on its <see cref="JobSchedule"/>, the same way for every job.</summary>
internal sealed class JobHost<TJob> : BackgroundService
    where TJob : IScheduledJob
{
    private readonly JobSchedule _schedule;
    private readonly IServiceScopeFactory _scopes;
    private readonly IJobRecorder _recorder;
    private readonly TimeProvider _time;
    private readonly ILogger<JobHost<TJob>> _logger;
    private readonly bool _switchedOff;

    public JobHost(JobRegistration<TJob> registration, IServiceScopeFactory scopes, IJobRecorder recorder, TimeProvider time, ILogger<JobHost<TJob>> logger, IOptions<JobSettings> settings)
    {
        _schedule = registration.Schedule;
        _scopes = scopes;
        _recorder = recorder;
        _time = time;
        _logger = logger;
        _switchedOff = settings.Value.Off.Contains(_schedule.Name, StringComparer.Ordinal);
    }

    private bool Enabled => _schedule.Enabled && !_switchedOff;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _recorder.Register(_schedule, Enabled);
        if (!Enabled)
        {
            if (_switchedOff)
            {
                JobHostLog.SwitchedOffBySettings(_logger, _schedule.Name);
            }
            else
            {
                JobHostLog.SwitchedOff(_logger, _schedule.Name);
            }

            return;
        }

        try
        {
            if (_schedule.StartDelay > TimeSpan.Zero)
            {
                await Task.Delay(_schedule.StartDelay, _time, stoppingToken);
            }

            await Step("start", (job, token) => job.StartAsync(token), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                var wait = await Pass(stoppingToken);
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, _time, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        if (Enabled)
        {
            // After the last pass, and with the host's shutdown token rather than the stopping token, which is already
            // cancelled: the step can finish its work, but is cut short when the host's shutdown timeout runs out.
            await Step("stop", (job, token) => job.StopAsync(token), cancellationToken);
        }
    }

    /// <summary>Runs one pass in a scope of its own and says how long to wait for the next.</summary>
    internal async Task<TimeSpan> Pass(CancellationToken cancellationToken)
    {
        var started = _time.GetUtcNow();
        var clock = _time.GetTimestamp();

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<TJob>();
            var hold = job.WaitBeforePass(started);
            if (hold > TimeSpan.Zero)
            {
                return hold;
            }

            _recorder.Began(_schedule.Name, started);
            var pass = await job.RunPassAsync(cancellationToken);
            var took = _time.GetElapsedTime(clock);
            _recorder.Passed(_schedule.Name, started, took, pass.Summary);

            return pass.WaitAfter(took);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // One bad pass must not stop the job for good.
            JobHostLog.PassFailed(_logger, exception, _schedule.Name);
            _recorder.Failed(_schedule.Name, started, _time.GetElapsedTime(clock), $"{exception.GetType().Name}: {exception.Message}");

            return _schedule.RetryAfterFailure;
        }
    }

    private async Task Step(string step, Func<TJob, CancellationToken, Task> run, CancellationToken cancellationToken)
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
