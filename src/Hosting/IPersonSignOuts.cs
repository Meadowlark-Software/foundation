namespace Meadowlark.Foundation.Hosting;

/// <summary>Provides a method that signs a person out of every session, such as when an administrator bars them.</summary>
/// <remarks>
/// <c>AddCookieSignIn</c> in <c>Meadowlark.Foundation.Web</c> registers an implementation for sessions kept in the cookie,
/// and <c>AddPostgresSessions</c> in <c>Meadowlark.Foundation.Persistence.Postgres</c> one for sessions kept in the
/// database. When a person signs out, all their sessions end through it too. To use your own implementation, register it
/// before <c>AddCookieSignIn</c>; it must end the sessions itself, or have them refused.
/// </remarks>
public interface IPersonSignOuts
{
    /// <summary>Ends every session that a person started before now. The person can sign in again immediately.</summary>
    /// <param name="person">
    /// The person's key, from <see cref="PersonClaims.PersonKey"/>: their <c>NameIdentifier</c> claim or, without one,
    /// their <c>Name</c> claim.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentException"><paramref name="person"/> is empty.</exception>
    /// <remarks>
    /// Each browser that holds one of the sessions receives 401 on its next request. If the store that ends them cannot be
    /// reached, its exception propagates and the sessions remain. The method does not take part in the caller's
    /// transaction. To bar a person, save that change first; otherwise, they could sign in again before it is saved.
    /// </remarks>
    Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken);
}
