namespace Meadowlark.Foundation.Jobs;

/// <summary>Defines where the job hosts record what each job did, which <see cref="IJobBoard"/> reads.</summary>
internal interface IJobRecorder
{
    /// <summary>Adds a job, or resets one that is already registered.</summary>
    void Register(JobSchedule schedule, bool enabled);

    /// <summary>Records why the job is not running here: another process holds it, the lock cannot be reached, or neither.</summary>
    void StandsBy(string name, JobStandby standby);

    /// <summary>Records that a pass began.</summary>
    void Began(string name, DateTimeOffset at);

    /// <summary>Records a pass that succeeded.</summary>
    void Passed(string name, DateTimeOffset started, TimeSpan took, string? summary);

    /// <summary>Records a pass that failed, with a message such as the exception's type and message.</summary>
    void Failed(string name, DateTimeOffset started, TimeSpan took, string message);

    /// <summary>Gets the status of every registered job, ordered by name.</summary>
    IReadOnlyList<JobStatus> Snapshot();
}
