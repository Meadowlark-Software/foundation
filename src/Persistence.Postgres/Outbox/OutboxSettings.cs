using Meadowlark.Foundation.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>How a context's outbox is delivered, given in code or read from a configuration section with <c>SettingsReader</c>.</summary>
public sealed record OutboxSettings : ICheckedSettings
{
    /// <summary>The name of the scheduled job that delivers it, such as <c>orders-outbox</c>; it must be set.</summary>
    public string JobName { get; init; } = "";

    /// <summary>How long the job waits, once the outbox is empty, before looking again.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The most events one pass delivers; a full batch is followed by another pass at once.</summary>
    public int BatchSize { get; init; } = 100;

    /// <summary>
    /// How many deliveries of one event may fail before it is set aside as stuck, 80 unless set: with the waits doubling
    /// from <see cref="FirstRetry"/> to <see cref="LongestRetry"/>, ten seconds to an hour unless set, about three days, so a weekend's outage does not strand events. A stuck event stays in the table with its last error, is no longer
    /// tried, and is counted and logged; <see cref="IStuckOutboxMessages{TContext}"/> lists it and tries it again once
    /// its handler is fixed.
    /// </summary>
    public int MaxAttempts { get; init; } = 80;

    /// <summary>How long to wait after an event's first failed delivery, ten seconds unless set; each failure after it doubles the wait.</summary>
    public TimeSpan FirstRetry { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The longest wait between deliveries of an event that keeps failing, an hour unless set.</summary>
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
