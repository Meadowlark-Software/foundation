namespace Meadowlark.Foundation.Hosting;

/// <summary>Provides a method that signs a person out of every session, such as when an administrator bars them.</summary>
/// <remarks>
/// <c>AddCookieSignIn</c> in <c>Meadowlark.Foundation.Web</c> registers it, for sessions kept in the cookie, and
/// <c>AddPostgresSessions</c> in <c>Meadowlark.Foundation.Persistence.Postgres</c> for sessions kept in the database. A
/// person signing out ends all their sessions through it too. An implementation of the service's own, registered before
/// <c>AddCookieSignIn</c>, must itself end the sessions, or have them refused.
/// </remarks>
public interface IPersonSignOuts
{
    /// <summary>Ends every session of a person signed in before now. The person may sign in again immediately.</summary>
    /// <param name="person">
    /// The person's key, from <see cref="PersonClaims.PersonKey"/>: their <c>NameIdentifier</c> claim, otherwise their
    /// <c>Name</c>.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentException"><paramref name="person"/> is empty.</exception>
    /// <remarks>
    /// Each browser holding one of the sessions receives 401 on its next request. When the store that ends them cannot be
    /// reached, its exception propagates, so the caller knows the sessions still stand. It does not take part in the
    /// caller's transaction: to bar a person, save that first, or they could sign in again before it is saved.
    /// </remarks>
    Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken);
}
