namespace Meadowlark.Foundation.Hosting.Jobs;

/// <summary>
/// Work a host runs over and over in the background. The job says what a pass does and when the next comes; the host runs
/// every job the same way: the wait before the first pass, a scope of its own for each pass, a failed pass logged and
/// recorded without stopping the job, each pass recorded on the <see cref="IJobBoard"/>, and stopping with the host.
/// </summary>
/// <remarks>A job is a singleton, so it may keep what it needs between passes.</remarks>
public interface IScheduledJob
{
    /// <summary>A short name that is the job's key on the board and in <see cref="JobSettings.Off"/>, such as <c>market-sweeper</c>.</summary>
    string Name { get; }

    /// <summary>What the job does, for a person reading a status page.</summary>
    string Description { get; }

    /// <summary>Whether the job runs at all; a job that is off is shown so on the board and never started.</summary>
    bool Enabled { get; }

    /// <summary>How long to wait after the host starts before the start step and the first pass.</summary>
    TimeSpan StartDelay { get; }

    /// <summary>How long to wait after a failed pass before the next.</summary>
    TimeSpan RetryAfterFailure { get; }

    /// <summary>
    /// How long a pass about to start at <paramref name="now"/> waits instead, such as until a source's maintenance
    /// window ends; zero to run now. The pass is not recorded on the board when it waits.
    /// </summary>
    TimeSpan WaitBeforePass(DateTimeOffset now) => TimeSpan.Zero;

    /// <summary>Done once, after the start delay and before the first pass, in a scope of its own. A failure is logged and the job starts anyway.</summary>
    Task StartAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>One pass, in a scope of its own; it says when the next pass comes.</summary>
    Task<JobPass> RunPassAsync(IServiceProvider services, CancellationToken cancellationToken);

    /// <summary>Done once as the host stops, after the last pass, in a scope of its own. A failure is logged.</summary>
    Task StopAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
