namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>What a job did last, as the <see cref="IJobBoard"/> holds it.</summary>
/// <param name="Name">The job's key.</param>
/// <param name="Description">What the job does.</param>
/// <param name="Enabled">Whether the job runs at all.</param>
/// <param name="Running">Whether a pass is under way now.</param>
/// <param name="LastStarted">When the latest pass began, whatever became of it.</param>
/// <param name="LastTook">How long the latest finished pass took.</param>
/// <param name="LastSucceeded">Whether the latest finished pass worked; null before any has finished.</param>
/// <param name="LastSummary">What the latest pass that worked said it did.</param>
/// <param name="LastFailed">When the latest failed pass began.</param>
/// <param name="LastError">The latest failure, as a type and a message; kept after later passes work, so a recent failure stays visible.</param>
/// <param name="Passes">How many passes worked since the process started.</param>
/// <param name="Failures">How many passes failed since the process started.</param>
public sealed record JobStatus(
    string Name,
    string Description,
    bool Enabled,
    bool Running,
    DateTimeOffset? LastStarted,
    TimeSpan? LastTook,
    bool? LastSucceeded,
    string? LastSummary,
    DateTimeOffset? LastFailed,
    string? LastError,
    long Passes,
    long Failures);
