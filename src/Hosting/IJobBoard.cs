namespace Meadowlark.Foundation.Hosting;

/// <summary>What every scheduled job did last, in the process's memory, for a status page; a restart starts it empty.</summary>
public interface IJobBoard
{
    /// <summary>Every job registered, ordered by name.</summary>
    IReadOnlyList<JobStatus> Snapshot();
}
