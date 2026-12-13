using System.Security.Claims;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// What the session's answer tells the client about the signed-in person beyond their name and roles, as the service
/// decides it, such as its own id for them and what they may switch between. <c>AddSessionDetails</c> registers it, and
/// the session's GET answers it as <c>details</c>.
/// </summary>
/// <remarks>
/// It is asked from the request's scope each time the client asks who is signed in, so it may read the service's
/// database. When it cannot tell, it throws a <see cref="ServiceUnavailableException"/>, and the session is answered 503.
/// </remarks>
public interface ISessionDetails
{
    /// <summary>
    /// The details of <paramref name="person"/>, written as JSON by their type, such as a record of the service's own; null
    /// for none, which leaves <c>details</c> out.
    /// </summary>
    ValueTask<object?> DetailsOfAsync(ClaimsPrincipal person, CancellationToken cancellationToken);
}
