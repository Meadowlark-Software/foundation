namespace Meadowlark.Foundation.Hosting;

/// <summary>
/// How the host runs a scheduled job, given when the job is registered. The timings may be changed per job by the
/// <c>Jobs:&lt;name&gt;</c> settings, as <see cref="JobSettings"/> says.
/// </summary>
public sealed record JobSchedule
{
    /// <summary>A short name that is the job's key on the board and in <see cref="JobSettings.Off"/>, such as <c>market-sweeper</c>.</summary>
    public required string Name { get; init; }

    /// <summary>What the job does, for a person reading a status page.</summary>
    public required string Description { get; init; }

    /// <summary>How long to wait after a failed pass before the next.</summary>
    public required TimeSpan RetryAfterFailure { get; init; }

    /// <summary>How long to wait after the host starts before the start step and the first pass.</summary>
    public TimeSpan StartDelay { get; init; } = TimeSpan.Zero;

    /// <summary>
    /// The most added to <see cref="StartDelay"/> at random, so jobs, or the same job in several processes, do not all
    /// start at once; none unless set.
    /// </summary>
    public TimeSpan StartJitter { get; init; } = TimeSpan.Zero;

    /// <summary>
    /// How long a process that another process keeps from the job, through the <see cref="IJobLock"/>, waits before
    /// trying to take it again.
    /// </summary>
    public TimeSpan RetryWhileHeldElsewhere { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Whether the job runs at all, such as only when its sources are configured; a job that is off is shown so on the board.</summary>
    public bool Enabled { get; init; } = true;
}
