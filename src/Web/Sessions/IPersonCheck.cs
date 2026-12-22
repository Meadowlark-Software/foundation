using System.Security.Claims;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Defines a service's check of whether a signed-in person may keep their session, such as whether their account still
/// exists.
/// </summary>
/// <remarks>
/// <para>
/// <c>AddPersonCheck</c> registers it. It is called from the request's scope on every request that carries a session and
/// is routed to an endpoint that does not allow anonymous requests, so cache the answer if a call costs more than a one-row
/// read. A refused session ends immediately and the request is answered 401.
/// </para>
/// <para>
/// When it cannot decide, such as with its database down, it throws a <see cref="ServiceUnavailableException"/> or an
/// exception listed in <c>WebDefaults.ServiceUnavailableExceptions</c>, and the request is answered 503 with the session
/// kept.
/// </para>
/// </remarks>
public interface IPersonCheck
{
    /// <summary>Determines whether a signed-in person may keep their session.</summary>
    /// <param name="person">The person, as their session holds them.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is <see langword="true"/> if <paramref name="person"/> may keep the session; otherwise,
    /// <see langword="false"/>.
    /// </returns>
    /// <exception cref="ServiceUnavailableException">The check cannot be made now.</exception>
    ValueTask<bool> MayKeepSessionAsync(ClaimsPrincipal person, CancellationToken cancellationToken);
}
