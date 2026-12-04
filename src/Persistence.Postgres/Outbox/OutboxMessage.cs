namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>A row of an outbox table: one event waiting to be delivered.</summary>
internal sealed class OutboxMessage
{
    public long Id { get; set; }

    /// <summary>The name the event's type was added with.</summary>
    public required string Type { get; set; }

    /// <summary>The event as JSON.</summary>
    public required string Payload { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>How many deliveries have failed.</summary>
    public int Attempts { get; set; }

    /// <summary>When the event is next due to be delivered.</summary>
    public DateTimeOffset NextAttemptAt { get; set; }

    /// <summary>Why the latest delivery failed.</summary>
    public string? LastError { get; set; }
}
