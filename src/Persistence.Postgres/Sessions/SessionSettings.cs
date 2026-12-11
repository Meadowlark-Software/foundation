using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>
/// How the sessions kept in a context are swept, given to <c>AddPostgresSessions</c> in code or read from a
/// configuration section with <c>SettingsReader</c>.
/// </summary>
public sealed record SessionSettings : ICheckedSettings
{
    /// <summary>
    /// The name of the job that removes lapsed sessions, on the board and in <c>Jobs:Off</c>,
    /// <see cref="SessionHostApplicationBuilderExtensions.SweeperJobName"/> unless set.
    /// </summary>
    public string SweeperJobName { get; init; } = SessionHostApplicationBuilderExtensions.SweeperJobName;

    /// <summary>
    /// How long the job waits between sweeps, an hour unless set. A lapsed session is refused whether or not its row is
    /// still there, so the sweep only keeps the table small.
    /// </summary>
    public TimeSpan SweepInterval { get; init; } = TimeSpan.FromHours(1);

    /// <summary>How long the job waits after a sweep that failed, five minutes unless set.</summary>
    public TimeSpan RetryAfterFailure { get; init; } = TimeSpan.FromMinutes(5);

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check
        .Require(!string.IsNullOrWhiteSpace(SweeperJobName), nameof(SweeperJobName), "the name of the job that removes lapsed sessions; it is empty")
        .Require(SweepInterval > TimeSpan.Zero, nameof(SweepInterval), $"longer than zero; it is {SweepInterval}")
        .Require(RetryAfterFailure > TimeSpan.Zero, nameof(RetryAfterFailure), $"longer than zero; it is {RetryAfterFailure}");
}
