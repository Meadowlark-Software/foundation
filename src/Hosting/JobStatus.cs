namespace Meadowlark.Foundation.Hosting;

/// <summary>What a job did last, as the <see cref="IJobBoard"/> holds it.</summary>
public sealed record JobStatus
{
    /// <summary>The job's key.</summary>
    public required string Name { get; init; }

    /// <summary>What the job does.</summary>
    public required string Description { get; init; }

    /// <summary>Whether the job runs at all.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Whether another process runs the job, so this one stands by.</summary>
    public bool HeldElsewhere { get; init; }

    /// <summary>
    /// Whether this process stands by because the lock could not be asked for the job, such as during a database outage,
    /// rather than because another process holds it; the job may then run in no process until the lock answers again.
    /// </summary>
    public bool LockUnreachable { get; init; }

    /// <summary>Whether a pass is under way now.</summary>
    public bool Running { get; init; }

    /// <summary>When the latest pass began, whatever became of it.</summary>
    public DateTimeOffset? LastStarted { get; init; }

    /// <summary>How long the latest finished pass took.</summary>
    public TimeSpan? LastTook { get; init; }

    /// <summary>Whether the latest finished pass worked; null before any has finished.</summary>
    public bool? LastSucceeded { get; init; }

    /// <summary>What the latest pass that worked said it did.</summary>
    public string? LastSummary { get; init; }

    /// <summary>When the latest failed pass began.</summary>
    public DateTimeOffset? LastFailed { get; init; }

    /// <summary>The latest failure, as a type and a message; kept after later passes work, so a recent failure stays visible.</summary>
    public string? LastError { get; init; }

    /// <summary>How many passes worked since the process started.</summary>
    public long Passes { get; init; }

    /// <summary>How many passes failed since the process started.</summary>
    public long Failures { get; init; }
}
