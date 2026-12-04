using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>Runs one <see cref="IScheduledJob"/> in the host, the same way for every job.</summary>
internal sealed class JobHost<TJob> : BackgroundService
    where TJob : IScheduledJob
{
    private readonly TJob _job;
    private readonly IServiceScopeFactory _scopes;
    private readonly IJobBoard _board;
    private readonly TimeProvider _time;
    private readonly ILogger<JobHost<TJob>> _logger;
    private readonly bool _switchedOff;

    public JobHost(TJob job, IServiceScopeFactory scopes, IJobBoard board, TimeProvider time, ILogger<JobHost<TJob>> logger, IOptions<JobSettings> settings)
    {
        _job = job;
        _scopes = scopes;
        _board = board;
        _time = time;
        _logger = logger;
        _switchedOff = settings.Value.Off.Contains(job.Name, StringComparer.Ordinal);
    }

    private bool Enabled => _job.Enabled && !_switchedOff;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _board.Register(_job.Name, _job.Description, Enabled);
        if (!Enabled)
        {
            if (_switchedOff)
            {
                JobHostLog.SwitchedOffBySettings(_logger, _job.Name);
            }
            else
            {
                JobHostLog.SwitchedOff(_logger, _job.Name);
            }

            return;
        }

        try
        {
            if (_job.StartDelay > TimeSpan.Zero)
            {
                await Task.Delay(_job.StartDelay, _time, stoppingToken);
            }

            await Step("start", _job.StartAsync, stoppingToken);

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
            await Step("stop", _job.StopAsync, cancellationToken);
        }
    }

    /// <summary>Runs one pass and says how long to wait for the next.</summary>
    internal async Task<TimeSpan> Pass(CancellationToken cancellationToken)
    {
        var started = _time.GetUtcNow();
        var hold = _job.WaitBeforePass(started);
        if (hold > TimeSpan.Zero)
        {
            return hold;
        }

        var clock = _time.GetTimestamp();
        _board.Began(_job.Name, started);

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var pass = await _job.RunPassAsync(scope.ServiceProvider, cancellationToken);
            var took = _time.GetElapsedTime(clock);
            _board.Passed(_job.Name, started, took, pass.Summary);

            return pass.WaitAfter(took);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // One bad pass must not stop the job for good.
            JobHostLog.PassFailed(_logger, exception, _job.Name);
            _board.Failed(_job.Name, started, _time.GetElapsedTime(clock), $"{exception.GetType().Name}: {exception.Message}");

            return _job.RetryAfterFailure;
        }
    }

    private async Task Step(string step, Func<IServiceProvider, CancellationToken, Task> run, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            await run(scope.ServiceProvider, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            JobHostLog.StepFailed(_logger, exception, step, _job.Name);
        }
    }
}
