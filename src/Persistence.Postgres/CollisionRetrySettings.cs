using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Represents the settings that control how <see cref="ICollisionRetry"/> retries work.</summary>
/// <remarks>Pass them to <c>AddPostgresServices</c>, or read them from a configuration section with <c>SettingsReader</c>.</remarks>
public sealed record CollisionRetrySettings : ICheckedSettings
{
    /// <summary>Gets the number of attempts, including the first, before the collision is thrown. The default is 5.</summary>
    public int MaxAttempts { get; init; } = 5;

    /// <summary>Gets the amount each wait between attempts grows by. The default is 20 milliseconds.</summary>
    /// <remarks>
    /// The first wait is one step, the second two steps, and so on, timed by the registered <see cref="TimeProvider"/>.
    /// </remarks>
    public TimeSpan WaitStep { get; init; } = TimeSpan.FromMilliseconds(20);

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check
        .Require(MaxAttempts >= 1, nameof(MaxAttempts), $"at least 1; it is {MaxAttempts}")
        .Require(WaitStep >= TimeSpan.Zero, nameof(WaitStep), $"zero or longer; it is {WaitStep}");
}
