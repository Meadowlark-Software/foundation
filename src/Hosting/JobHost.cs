using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting;

/// <summary>Runs one <see cref="IScheduledJob"/> in the host on its <see cref="JobSchedule"/>, the same way for every job.</summary>
/// <remarks>
/// The job runs only while this process holds it through the <see cref="IJobLock"/>. Another process that holds it
/// keeps this one standing by, trying again every <see cref="JobSchedule.RetryWhileHeldElsewhere"/>.
/// </remarks>
internal sealed class JobHost<TJob> : BackgroundService
    where TJob : IScheduledJob
{
    private readonly JobSchedule _schedule;
    private readonly JobRunner<TJob> _runner;
    private readonly IJobLock _lock;
    private readonly TimeProvider _time;
    private readonly ILogger<JobHost<TJob>> _logger;
    private readonly bool _switchedOff;

    // Set while this process holds the job; read by StopAsync once ExecuteAsync has returned.
    private IJobLease? _lease;

    public JobHost(JobRegistration<TJob> registration, JobRunner<TJob> runner, IJobLock jobLock, TimeProvider time, ILogger<JobHost<TJob>> logger, IOptions<JobSettings> settings)
    {
        _schedule = registration.Schedule;
        _runner = runner;
        _lock = jobLock;
        _time = time;
        _logger = logger;
        _switchedOff = settings.Value.SwitchesOff(_schedule.Name);
    }

    private bool Enabled => _schedule.Enabled && !_switchedOff;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _runner.Register(Enabled);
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
            // Spread, not secret: the generator only spares the host a Random to inject.
            var startWait = StartWait(_schedule, RandomNumberGenerator.GetInt32(int.MaxValue) / (double)int.MaxValue);
            if (startWait > TimeSpan.Zero)
            {
                await Task.Delay(startWait, _time, stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                _lease = await TakeAsync(stoppingToken);
                await _runner.Step("start", (job, token) => job.StartAsync(token), stoppingToken);
                await RunWhileHeldAsync(_lease, stoppingToken);
                await ReleaseAsync();
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);

        if (_lease is not null)
        {
            // After the last pass, and with the host's shutdown token rather than the stopping token, which is already
            // cancelled: the step can finish its work, but is cut short when the host's shutdown timeout runs out.
            await _runner.Step("stop", (job, token) => job.StopAsync(token), cancellationToken);
            await ReleaseAsync();
        }
    }

    /// <summary>
    /// Waits until this process holds the job, showing on the board while another does or while the lock cannot be
    /// reached.
    /// </summary>
    private async Task<IJobLease> TakeAsync(CancellationToken stoppingToken)
    {
        var shown = JobStandby.None;
        while (true)
        {
            switch (await TryTakeAsync(stoppingToken))
            {
                case TakeAttempt.Taken taken:
                    if (shown != JobStandby.None)
                    {
                        JobHostLog.TookOver(_logger, _schedule.Name);
                        _runner.StandsBy(JobStandby.None);
                    }

                    return taken.Lease;
                case TakeAttempt.Refused refused:
                    if (refused.Standby != shown)
                    {
                        // A lock that failed has logged why; saying another process runs the job would mislead.
                        if (refused.Standby == JobStandby.HeldElsewhere)
                        {
                            JobHostLog.HeldElsewhere(_logger, _schedule.Name);
                        }

                        shown = refused.Standby;
                        _runner.StandsBy(shown);
                    }

                    break;
            }

            await Task.Delay(_schedule.RetryWhileHeldElsewhere, _time, stoppingToken);
        }
    }

    private Task<TakeAttempt> TryTakeAsync(CancellationToken stoppingToken) =>
        AskLockAsync<TakeAttempt>(
            async token => await _lock.TryTakeAsync(_schedule.Name, token) is { } lease
                ? new TakeAttempt.Taken(lease)
                : new TakeAttempt.Refused(JobStandby.HeldElsewhere),
            new TakeAttempt.Refused(JobStandby.LockUnreachable),
            stoppingToken);

    private async Task RunWhileHeldAsync(IJobLease lease, CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (!await IsHeldAsync(lease, stoppingToken))
            {
                JobHostLog.Lost(_logger, _schedule.Name);
                return;
            }

            var wait = await _runner.Pass(stoppingToken);
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, _time, stoppingToken);
            }
        }
    }

    private Task<bool> IsHeldAsync(IJobLease lease, CancellationToken stoppingToken) =>
        AskLockAsync(lease.IsHeldAsync, false, stoppingToken);

    /// <summary>
    /// Asks the lock something, answering <paramref name="failed"/> when it fails so the job stands by rather than the
    /// host stopping; only the host's stopping is let through.
    /// </summary>
    private async Task<T> AskLockAsync<T>(Func<CancellationToken, Task<T>> ask, T failed, CancellationToken stoppingToken)
    {
        try
        {
            return await ask(stoppingToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            JobHostLog.LockFailed(_logger, exception, _schedule.Name);
            return failed;
        }
    }

    private closed record TakeAttempt
    {
        public sealed record Taken(IJobLease Lease) : TakeAttempt;

        public sealed record Refused(JobStandby Standby) : TakeAttempt;
    }

    private async Task ReleaseAsync()
    {
        var lease = _lease;
        _lease = null;
        if (lease is null)
        {
            return;
        }

        try
        {
            await lease.DisposeAsync();
        }
        catch (Exception exception)
        {
            // Letting go is best effort: a lock that cannot be released is lost with its connection.
            JobHostLog.LockFailed(_logger, exception, _schedule.Name);
        }
    }

    /// <summary>The wait before the job starts: its start delay and <paramref name="sample"/>, from 0 to 1, of its jitter.</summary>
    internal static TimeSpan StartWait(JobSchedule schedule, double sample) => schedule.StartDelay + (schedule.StartJitter * sample);
}
