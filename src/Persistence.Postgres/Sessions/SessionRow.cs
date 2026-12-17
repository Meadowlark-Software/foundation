namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Represents a row of the sessions table: one signed-in session.</summary>
internal sealed class SessionRow
{
    /// <summary>Gets or sets the random key, which is all the session cookie holds.</summary>
    public required string Key { get; set; }

    /// <summary>Gets or sets the person the session belongs to, or <see langword="null"/> if the ticket names nobody.</summary>
    public string? Person { get; set; }

    /// <summary>Gets or sets the ticket, protected with data protection because it holds the person's claims.</summary>
    public required string Ticket { get; set; }

    /// <summary>Gets or sets the time the session expires unless renewed; the sweeper removes it after.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
}
