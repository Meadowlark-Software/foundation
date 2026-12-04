namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// Work a host runs over and over in the background, on the <see cref="JobSchedule"/> it was registered with. The host
/// runs every job the same way: the wait before the first pass, a failed pass logged and recorded without stopping the
/// job, each pass recorded on the <see cref="IJobBoard"/>, and stopping with the host.
/// </summary>
/// <remarks>
/// The job is resolved from a scope of its own for each pass and each step, so it takes its dependencies through its
/// constructor; what it keeps between passes belongs in a singleton it depends on.
/// </remarks>
public interface IScheduledJob
{
    /// <summary>One pass; it says when the next pass comes.</summary>
    Task<JobPass> RunPassAsync(CancellationToken cancellationToken);

    /// <summary>
    /// How long a pass about to start at <paramref name="now"/> waits instead, such as until a source's maintenance
    /// window ends; zero to run now. The pass is not recorded on the board when it waits.
    /// </summary>
    TimeSpan WaitBeforePass(DateTimeOffset now) => TimeSpan.Zero;

    /// <summary>
    /// Done after the start delay and before the first pass, each time this process takes the job through the
    /// <see cref="IJobLock"/>. A failure is logged and the job starts anyway.
    /// </summary>
    Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Done as the host stops, after the last pass, when this process holds the job. A failure is logged.</summary>
    Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
