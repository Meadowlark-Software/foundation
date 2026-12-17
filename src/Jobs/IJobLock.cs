namespace Meadowlark.Foundation.Jobs;

/// <summary>Provides a lock that runs each scheduled job in only one process at a time.</summary>
/// <remarks>
/// <c>AddJobsServices</c> registers a lock that always grants the job, for a service that runs as one process.
/// <c>Meadowlark.Foundation.Persistence.Postgres</c> provides one that uses a Postgres advisory lock.
/// </remarks>
public interface IJobLock
{
    /// <summary>Tries to take a job for this process.</summary>
    /// <param name="jobName">The name of the job.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the lease, or <see langword="null"/> if another process holds the job.</returns>
    Task<IJobLease?> TryTakeAsync(string jobName, CancellationToken cancellationToken);
}
