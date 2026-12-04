namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>What every scheduled job did last, in the process's memory, for a status page; a restart starts it empty.</summary>
public interface IJobBoard
{
    /// <summary>Adds a job, or resets one already there.</summary>
    void Register(string name, string description, bool enabled);

    /// <summary>Records that a pass began.</summary>
    void Began(string name, DateTimeOffset at);

    /// <summary>Records a pass that worked.</summary>
    void Passed(string name, DateTimeOffset started, TimeSpan took, string? summary);

    /// <summary>Records a pass that failed, with a message such as the exception's type and message.</summary>
    void Failed(string name, DateTimeOffset started, TimeSpan took, string message);

    /// <summary>Every job registered, ordered by name.</summary>
    IReadOnlyList<JobStatus> Snapshot();
}
