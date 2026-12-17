namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Represents a row of an outbox table: one event waiting to be delivered.</summary>
internal sealed class OutboxMessage
{
    public long Id { get; set; }

    /// <summary>Gets or sets the name the event's type was added with.</summary>
    public required string Type { get; set; }

    /// <summary>Gets or sets the event as JSON.</summary>
    public required string Payload { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets the number of failed deliveries.</summary>
    public int Attempts { get; set; }

    /// <summary>Gets or sets the time the event is next due to be delivered.</summary>
    public DateTimeOffset NextAttemptAt { get; set; }

    /// <summary>Gets or sets the error of the latest failed delivery.</summary>
    public string? LastError { get; set; }
}
