namespace Meadowlark.Foundation.Hosting;

/// <summary>Where the job hosts record what each job did; read through <see cref="IJobBoard"/>.</summary>
internal interface IJobRecorder
{
    /// <summary>Adds a job, or resets one already there.</summary>
    void Register(JobSchedule schedule, bool enabled);

    /// <summary>Records whether another process runs the job.</summary>
    void HeldElsewhere(string name, bool held);

    /// <summary>Records that a pass began.</summary>
    void Began(string name, DateTimeOffset at);

    /// <summary>Records a pass that worked.</summary>
    void Passed(string name, DateTimeOffset started, TimeSpan took, string? summary);

    /// <summary>Records a pass that failed, with a message such as the exception's type and message.</summary>
    void Failed(string name, DateTimeOffset started, TimeSpan took, string message);

    /// <summary>Every job registered, ordered by name.</summary>
    IReadOnlyList<JobStatus> Snapshot();
}
