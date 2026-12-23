using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Represents the settings that control how expired sessions are removed.</summary>
/// <remarks>Pass them to <c>AddPostgresSessions</c>, or read them from a configuration section with <c>SettingsReader</c>.</remarks>
public sealed record SessionSettings : ICheckedSettings
{
    /// <summary>
    /// Gets the name of the job that removes expired sessions, as used on the job board and in the <c>Jobs</c> settings. The default
    /// is <see cref="SessionHostApplicationBuilderExtensions.SweeperJobName"/>.
    /// </summary>
    public string SweeperJobName { get; init; } = SessionHostApplicationBuilderExtensions.SweeperJobName;

    /// <summary>Gets the time between sweeps. The default is 1 hour.</summary>
    /// <remarks>An expired session is rejected whether or not its row remains, so the sweep only keeps the table small.</remarks>
    public TimeSpan SweepInterval { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Gets the time the job waits after a failed sweep. The default is 5 minutes.</summary>
    public TimeSpan RetryAfterFailure { get; init; } = TimeSpan.FromMinutes(5);

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check
        .Require(!string.IsNullOrWhiteSpace(SweeperJobName), nameof(SweeperJobName), "the name of the job that removes expired sessions; it is empty")
        .Require(SweepInterval > TimeSpan.Zero, nameof(SweepInterval), $"longer than zero; it is {SweepInterval}")
        .Require(RetryAfterFailure > TimeSpan.Zero, nameof(RetryAfterFailure), $"longer than zero; it is {RetryAfterFailure}");
}
