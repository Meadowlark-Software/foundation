namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>A row of the sessions table: one signed-in session, as the cookie handler hands it over.</summary>
internal sealed class SessionRow
{
    /// <summary>The random key the session cookie holds, and nothing else.</summary>
    public required string Key { get; set; }

    /// <summary>Who the session belongs to, so all of one person's sessions can be ended; none when the ticket names nobody.</summary>
    public string? Person { get; set; }

    /// <summary>The ticket, protected by data protection, since it holds the person's claims.</summary>
    public required string Ticket { get; set; }

    /// <summary>When the session lapses unless renewed; the sweeper removes it after.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
}
