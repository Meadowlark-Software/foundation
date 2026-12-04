namespace Meadowlark.Foundation.Hosting;

/// <summary>Decides which of a service's replicas runs each scheduled job, so a job runs in one process at a time.</summary>
/// <remarks>
/// <c>AddHostingServices</c> registers one that always grants the job, for a service that runs as one process.
/// <c>Meadowlark.Foundation.Persistence.Postgres</c> has one that uses a Postgres advisory lock.
/// </remarks>
public interface IJobLock
{
    /// <summary>Makes this process the one that runs the named job, or returns null when another process does.</summary>
    Task<IJobLease?> TryTakeAsync(string jobName, CancellationToken cancellationToken);
}
