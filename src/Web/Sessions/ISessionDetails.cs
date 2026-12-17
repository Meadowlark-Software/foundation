using System.Security.Claims;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Defines a service's details of the signed-in person beyond their name and roles, such as its own id for them, which the
/// session's GET returns as <c>details</c>.
/// </summary>
/// <remarks>
/// <c>AddSessionDetails</c> registers it. It is called from the request's scope on each session GET, so it may read the
/// service's database. When it cannot respond, it throws a <see cref="ServiceUnavailableException"/>, and the session is
/// answered 503.
/// </remarks>
public interface ISessionDetails
{
    /// <summary>Gets the details of a signed-in person.</summary>
    /// <param name="person">The signed-in person.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is the details, serialized as JSON by their runtime type, or <see langword="null"/> to omit
    /// <c>details</c>.
    /// </returns>
    /// <exception cref="ServiceUnavailableException">The details cannot be found now.</exception>
    ValueTask<object?> DetailsOfAsync(ClaimsPrincipal person, CancellationToken cancellationToken);
}
