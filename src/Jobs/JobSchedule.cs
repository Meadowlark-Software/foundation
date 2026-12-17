namespace Meadowlark.Foundation.Jobs;

/// <summary>Represents how the host runs a scheduled job.</summary>
/// <remarks>The <c>Jobs:&lt;name&gt;</c> configuration settings can override the timings; see <see cref="JobSettings"/>.</remarks>
public sealed record JobSchedule
{
    /// <summary>Gets the job's unique name, such as <c>market-sweeper</c>.</summary>
    public required string Name { get; init; }

    /// <summary>Gets a description of the job for a status page.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the delay before the next pass after a pass fails.</summary>
    public required TimeSpan RetryAfterFailure { get; init; }

    /// <summary>Gets the delay after the host starts before the job starts. The default is <see cref="TimeSpan.Zero"/>.</summary>
    public TimeSpan StartDelay { get; init; } = TimeSpan.Zero;

    /// <summary>
    /// Gets the maximum random time added to <see cref="StartDelay"/>, so jobs do not all start at once. The default is
    /// <see cref="TimeSpan.Zero"/>.
    /// </summary>
    public TimeSpan StartJitter { get; init; } = TimeSpan.Zero;

    /// <summary>
    /// Gets the delay before this process tries again to take a job that another process holds, or whose lock it cannot
    /// reach. The default is 30 seconds.
    /// </summary>
    public TimeSpan RetryWhileHeldElsewhere { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets a value indicating whether the job runs. The default is <see langword="true"/>.</summary>
    /// <remarks>A disabled job still appears on the board.</remarks>
    public bool Enabled { get; init; } = true;
}
