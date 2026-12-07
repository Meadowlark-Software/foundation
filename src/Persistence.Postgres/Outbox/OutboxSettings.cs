namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>How a context's outbox is delivered.</summary>
public sealed record OutboxSettings
{
    /// <summary>The name of the scheduled job that delivers it, such as <c>orders-outbox</c>.</summary>
    public required string JobName { get; init; }

    /// <summary>How long the job waits, once the outbox is empty, before looking again.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The most events one pass delivers; a full batch is followed by another pass at once.</summary>
    public int BatchSize { get; init; } = 100;

    /// <summary>
    /// How many deliveries of one event may fail before it is set aside as stuck, 80 unless set: with the waits doubling
    /// from ten seconds to an hour, about three days, so a weekend's outage does not strand events. A stuck event stays in the table with its last error, is no longer
    /// tried, and is counted and logged; <see cref="IStuckOutboxMessages{TContext}"/> lists it and tries it again once
    /// its handler is fixed.
    /// </summary>
    public int MaxAttempts { get; init; } = 80;
}
