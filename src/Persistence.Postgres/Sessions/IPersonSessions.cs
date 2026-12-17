namespace Meadowlark.Foundation.Persistence.Postgres.Sessions;

/// <summary>Provides a method that ends a person's sessions, such as when they change their password or are removed.</summary>
public interface IPersonSessions
{
    /// <summary>Ends every session of a person.</summary>
    /// <param name="person">
    /// The person's key, as <c>PersonKey()</c> in <c>Meadowlark.Foundation.Hosting</c> reads it: their <c>NameIdentifier</c>
    /// claim, or else their <c>Name</c>.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the number of sessions ended.</returns>
    /// <remarks>
    /// Each browser holding a session receives 401 on its next request. It runs on the context's connection, in its open
    /// transaction if any; changes the context tracks are not saved.
    /// </remarks>
    Task<int> EndAllAsync(string person, CancellationToken cancellationToken);
}
