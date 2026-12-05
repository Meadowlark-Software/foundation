namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Ends the sessions of one person on the server, such as when they change their password or are removed.</summary>
public interface IPersonSessions
{
    /// <summary>
    /// Ends every session of <paramref name="person"/>, the value of their <c>NameIdentifier</c> claim, or of their
    /// <c>Name</c> claim when they have none, at signing in. Each browser holding one is answered 401 on its next request.
    /// Runs on the context's connection, in its transaction when one is open; changes the context tracks are not saved.
    /// </summary>
    /// <returns>How many sessions were ended.</returns>
    Task<int> EndAllAsync(string person, CancellationToken cancellationToken);
}
