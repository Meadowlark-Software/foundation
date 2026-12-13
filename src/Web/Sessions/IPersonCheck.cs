using System.Security.Claims;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Whether a signed-in person may keep their session, as the service decides it, such as whether their account still
/// exists. <c>AddPersonCheck</c> registers it, and a session it refuses ends at once, as if the person had signed out.
/// </summary>
/// <remarks>
/// It is asked on every request that carries a session and is routed to an endpoint that does not allow anonymous
/// requests, from that request's scope, so a refusal counts from the person's next request; cache in it if asking costs
/// more than a read of one row. When it cannot tell, such as with its database down, it throws a
/// <see cref="ServiceUnavailableException"/> or an exception named in <c>WebDefaults.ServiceUnavailableExceptions</c>,
/// and the request is answered 503 with the session kept, rather than everyone being signed out.
/// </remarks>
public interface IPersonCheck
{
    /// <summary>Whether <paramref name="person"/>, as their session holds them, may keep it.</summary>
    ValueTask<bool> MayKeepSessionAsync(ClaimsPrincipal person, CancellationToken cancellationToken);
}
