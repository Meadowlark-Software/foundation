namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>
/// Jobs switched off by settings, on top of each job's own <see cref="IScheduledJob.Enabled"/>, so a developer can leave
/// a job out on their own machine. Settings can switch a job off, never on.
/// </summary>
public sealed record JobSettings
{
    /// <summary>The configuration section the composition root binds this from.</summary>
    public const string SectionName = "Jobs";

    /// <summary>The names of the jobs to leave off, such as <c>Jobs:Off:0=market-sweeper</c>.</summary>
    public IReadOnlyList<string> Off { get; init; } = [];
}
