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
}
