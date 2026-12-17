namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Provides a method that signs a person out of every session, such as when an administrator bars them.</summary>
/// <remarks>
/// Every session of theirs signed in before now, in any browser and on any instance that shares the app's
/// <c>IDistributedCache</c>, is refused from its next request. <c>AddCookieSignIn</c> registers it.
/// </remarks>
public interface IPersonSignOuts
{
    /// <summary>Ends every session of a person signed in before now. The person may sign in again immediately.</summary>
    /// <param name="person">
    /// The person's key, from <c>PersonKey()</c> in <c>Meadowlark.Foundation.Hosting</c>: their <c>NameIdentifier</c> claim,
    /// otherwise their <c>Name</c>.
    /// </param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <exception cref="ArgumentException"><paramref name="person"/> is empty.</exception>
    /// <exception cref="TimeoutException">The cache did not respond within one second.</exception>
    /// <remarks>
    /// Unlike a person signing out of a session, this method lets the cache's exception propagate when the cache is
    /// unreachable, so the caller knows the sessions are still valid.
    /// </remarks>
    Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken);
}
