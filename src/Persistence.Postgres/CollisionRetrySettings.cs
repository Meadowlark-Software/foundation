using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// How <see cref="ICollisionRetry"/> tries again work that collided with another transaction, given to
/// <c>AddPostgresServices</c> in code or read from a configuration section with <c>SettingsReader</c>.
/// </summary>
public sealed record CollisionRetrySettings : ICheckedSettings
{
    /// <summary>How many times the work is tried in all before the collision is thrown, five unless set.</summary>
    public int MaxAttempts { get; init; } = 5;

    /// <summary>
    /// How much longer each wait is than the one before, 20 milliseconds unless set: the first wait is one step, the
    /// second two, and so on.
    /// </summary>
    public TimeSpan WaitStep { get; init; } = TimeSpan.FromMilliseconds(20);

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check
        .Require(MaxAttempts >= 1, nameof(MaxAttempts), $"at least 1; it is {MaxAttempts}")
        .Require(WaitStep >= TimeSpan.Zero, nameof(WaitStep), $"zero or longer; it is {WaitStep}");
}
