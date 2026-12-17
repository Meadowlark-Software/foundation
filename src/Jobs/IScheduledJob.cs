namespace Meadowlark.Foundation.Jobs;

/// <summary>Defines work that a host runs repeatedly in the background, on the <see cref="JobSchedule"/> it was registered with.</summary>
/// <remarks>
/// The job is resolved from a new scope for each pass and step, so state kept between passes belongs in a singleton it
/// depends on. A failed pass is logged and recorded on the <see cref="IJobBoard"/> without stopping the job.
/// </remarks>
public interface IScheduledJob
{
    /// <summary>Runs one pass of the job.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result says when the next pass runs.</returns>
    Task<JobPass> RunPassAsync(CancellationToken cancellationToken);

    /// <summary>Gets how long to delay a pass that is about to start, such as until a maintenance window ends.</summary>
    /// <param name="now">The time the pass would start.</param>
    /// <returns>The delay, or <see cref="TimeSpan.Zero"/> to run the pass now. The default is <see cref="TimeSpan.Zero"/>.</returns>
    /// <remarks>A delayed pass is not recorded on the board.</remarks>
    TimeSpan WaitBeforePass(DateTimeOffset now) => TimeSpan.Zero;

    /// <summary>Runs before the first pass, each time this process takes the job through the <see cref="IJobLock"/>.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>A failure is logged, and the job starts anyway.</remarks>
    Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Runs after the last pass when the host stops, if this process holds the job.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>A failure is logged.</remarks>
    Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
