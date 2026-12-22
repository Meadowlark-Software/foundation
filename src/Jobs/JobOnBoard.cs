namespace Meadowlark.Foundation.Jobs;

/// <summary>
/// Represents a job on the board as <c>MapJobBoard</c> returns it, with durations in milliseconds. Use it when one
/// process serves the board of another, such as an API that shows its worker's jobs.
/// </summary>
/// <remarks>
/// Its JSON, with the web defaults' camel case, matches <c>JobOnBoard</c> in <c>@meadowlark-software/angular</c>. Create
/// each entry with <see cref="Of"/> where the jobs run, send the entries over the app's own transport, and return the list
/// from an endpoint that requires a role, because <see cref="LastError"/> contains an exception's message.
/// </remarks>
public sealed record JobOnBoard
{
    /// <summary>Gets the job's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the job's description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets a value indicating whether the job is enabled.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Gets a value indicating whether another process holds the job.</summary>
    public required bool HeldElsewhere { get; init; }

    /// <summary>Gets a value indicating whether the process that sent the board cannot reach the job's lock.</summary>
    public required bool LockUnreachable { get; init; }

    /// <summary>Gets a value indicating whether a pass is running.</summary>
    public required bool Running { get; init; }

    /// <summary>Gets the time the latest pass started.</summary>
    public DateTimeOffset? LastStarted { get; init; }

    /// <summary>Gets the duration of the latest finished pass, in milliseconds.</summary>
    public double? LastTookMilliseconds { get; init; }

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
    public string? LastError { get; init; }

    /// <summary>Gets the number of successful passes since the process started.</summary>
    public required long Passes { get; init; }

    /// <summary>Gets the number of failed passes since the process started.</summary>
    public required long Failures { get; init; }

    /// <summary>Creates the board's entry for a job's status.</summary>
    /// <param name="job">The job's status, from <see cref="IJobBoard.Snapshot"/>.</param>
    /// <returns>The entry, with <see cref="JobStatus.LastTook"/> in milliseconds.</returns>
    public static JobOnBoard Of(JobStatus job) => new()
    {
        Name = job.Name,
        Description = job.Description,
        Enabled = job.Enabled,
        HeldElsewhere = job.HeldElsewhere,
        LockUnreachable = job.LockUnreachable,
        Running = job.Running,
        LastStarted = job.LastStarted,
        LastTookMilliseconds = job.LastTook?.TotalMilliseconds,
        LastSucceeded = job.LastSucceeded,
        LastSummary = job.LastSummary,
        LastFailed = job.LastFailed,
        LastError = job.LastError,
        Passes = job.Passes,
        Failures = job.Failures,
    };
}
