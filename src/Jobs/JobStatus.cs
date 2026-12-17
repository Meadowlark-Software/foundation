namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents the status of a scheduled job on the <see cref="IJobBoard"/>.</summary>
public sealed record JobStatus
{
    /// <summary>Gets the job's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the job's description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets a value indicating whether the job is enabled.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Gets a value indicating whether another process holds the job.</summary>
    public bool HeldElsewhere { get; init; }

    /// <summary>Gets a value indicating whether this process cannot reach the job's lock, such as during a database outage.</summary>
    /// <remarks>The job may run in no process until the lock is reachable again.</remarks>
    public bool LockUnreachable { get; init; }

    /// <summary>Gets a value indicating whether a pass is running.</summary>
    public bool Running { get; init; }

    /// <summary>Gets the time the latest pass started.</summary>
    public DateTimeOffset? LastStarted { get; init; }

    /// <summary>Gets the duration of the latest finished pass.</summary>
    public TimeSpan? LastTook { get; init; }

    /// <summary>
    /// Gets a value indicating whether the latest finished pass succeeded, or <see langword="null"/> if no pass has
    /// finished.
    /// </summary>
    public bool? LastSucceeded { get; init; }

    /// <summary>Gets the summary of the latest successful pass.</summary>
    public string? LastSummary { get; init; }

    /// <summary>Gets the time the latest failed pass started.</summary>
    public DateTimeOffset? LastFailed { get; init; }

    /// <summary>Gets the exception type and message of the latest failed pass.</summary>
    /// <remarks>It is kept after later passes succeed, so a recent failure stays visible.</remarks>
    public string? LastError { get; init; }

    /// <summary>Gets the number of successful passes since the process started.</summary>
    public long Passes { get; init; }

    /// <summary>Gets the number of failed passes since the process started.</summary>
    public long Failures { get; init; }
}
