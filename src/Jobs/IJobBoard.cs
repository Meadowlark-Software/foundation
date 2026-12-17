namespace Meadowlark.Foundation.Jobs;

/// <summary>Provides the status of every scheduled job in this process, such as for a status page.</summary>
/// <remarks>Statuses are held in memory, so they start empty when the process restarts.</remarks>
public interface IJobBoard
{
    /// <summary>Gets the status of every registered job.</summary>
    /// <returns>The statuses, ordered by job name.</returns>
    IReadOnlyList<JobStatus> Snapshot();
}
