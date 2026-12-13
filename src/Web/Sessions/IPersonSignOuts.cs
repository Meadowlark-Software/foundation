namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Signs a person out everywhere, as signing out of a session does: every session of theirs signed in before now, in any
/// browser and on any instance that shares the app's <c>IDistributedCache</c>, is refused from its next request. For an
/// administrator who bars someone, or a change to a person's roles that their sessions must not outlive. <c>AddCookieSignIn</c>
/// registers it.
/// </summary>
public interface IPersonSignOuts
{
    /// <summary>
    /// Ends every session of <paramref name="person"/> signed in before now; the person may sign in again at once. The key
    /// is <c>PersonKey()</c>'s, from <c>Meadowlark.Foundation.Hosting</c>: their <c>NameIdentifier</c> claim, else their
    /// <c>Name</c>.
    /// </summary>
    /// <remarks>
    /// The cache's own exception goes on when it cannot be reached, or a <see cref="TimeoutException"/> when it does not
    /// answer within a second, unlike when a person signs out of a session, since the caller must then know their sessions
    /// still stand.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="person"/> is empty.</exception>
    Task SignOutEverywhereAsync(string person, CancellationToken cancellationToken);
}
