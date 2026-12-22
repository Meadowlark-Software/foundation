using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the hosted service that runs one <see cref="IScheduledJob"/> on its <see cref="JobSchedule"/>.</summary>
/// <remarks>
/// The job runs only while this process holds it through the <see cref="IJobLock"/>. Otherwise, this process stands by
/// and tries to take the job every <see cref="JobSchedule.RetryWhileHeldElsewhere"/>.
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

    // Set while this process holds the job. StopAsync reads it after ExecuteAsync returns.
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
            // The jitter does not need to be secure. This generator only avoids injecting a Random.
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
            // The stopping token is already canceled, so the step gets the host's shutdown token, which lets it finish its
            // work within the host's shutdown timeout.
            await _runner.Step("stop", (job, token) => job.StopAsync(token), cancellationToken);
            await ReleaseAsync();
        }
    }

    /// <summary>
    /// Waits until this process holds the job, showing on the board whether another process holds it or the lock cannot be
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
                        // A failure of the lock is already logged, and does not mean that another process runs the job.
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
    /// Calls the lock and returns <paramref name="failed"/> if the call fails, so the job stands by instead of stopping the
    /// host. Only cancellation by the host's stopping is rethrown.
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
            // Releasing is best effort. A lock that cannot be released is lost with its connection.
            JobHostLog.LockFailed(_logger, exception, _schedule.Name);
        }
    }

    /// <summary>Gets the delay before the job starts: its start delay plus <paramref name="sample"/>, from 0 to 1, of its jitter.</summary>
    internal static TimeSpan StartWait(JobSchedule schedule, double sample) => schedule.StartDelay + (schedule.StartJitter * sample);
}
