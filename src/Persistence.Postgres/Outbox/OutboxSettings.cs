using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Represents the settings that control how a context's outbox is delivered.</summary>
/// <remarks>Pass them in code, or read them from a configuration section with <c>SettingsReader</c>.</remarks>
public sealed record OutboxSettings : ICheckedSettings
{
    /// <summary>Gets the name of the scheduled job that delivers the outbox, such as <c>orders-outbox</c>. It is required.</summary>
    public string JobName { get; init; } = "";

    /// <summary>Gets the time the job waits, once the outbox is empty, before checking again. The default is 5 seconds.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the maximum number of events one pass delivers. The default is 100.</summary>
    /// <remarks>A full batch is followed immediately by another pass.</remarks>
    public int BatchSize { get; init; } = 100;

    /// <summary>Gets the number of failed deliveries after which an event is set aside as stuck. The default is 80.</summary>
    /// <remarks>
    /// With the default waits, 80 attempts span about three days, so a weekend's outage does not strand events. A stuck
    /// event stays in the table with its last error, is no longer retried, and is counted and logged;
    /// <see cref="IStuckOutboxMessages{TContext}"/> lists and retries it.
    /// </remarks>
    public int MaxAttempts { get; init; } = 80;

    /// <summary>Gets the wait after an event's first failed delivery. The default is 10 seconds.</summary>
    /// <remarks>Each later failure doubles the wait, up to <see cref="LongestRetry"/>.</remarks>
    public TimeSpan FirstRetry { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Gets the maximum wait between deliveries of an event that keeps failing. The default is 1 hour.</summary>
    public TimeSpan LongestRetry { get; init; } = TimeSpan.FromHours(1);

    /// <inheritdoc/>
    public void Check(SettingsCheck check) => check
        .Require(!string.IsNullOrWhiteSpace(JobName), nameof(JobName), "the name of the job that delivers it, such as \"orders-outbox\"; it is empty")
        .Require(PollInterval > TimeSpan.Zero, nameof(PollInterval), $"longer than zero; it is {PollInterval}")
        .Require(BatchSize >= 1, nameof(BatchSize), $"at least 1; it is {BatchSize}")
        .Require(MaxAttempts >= 1, nameof(MaxAttempts), $"at least 1; it is {MaxAttempts}")
        .Require(FirstRetry > TimeSpan.Zero, nameof(FirstRetry), $"longer than zero; it is {FirstRetry}")
        .Require(LongestRetry >= FirstRetry, nameof(LongestRetry), $"at least {nameof(FirstRetry)}, {FirstRetry}; it is {LongestRetry}");
}
