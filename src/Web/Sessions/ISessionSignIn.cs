using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Defines a sign-in method that maps its endpoints under the session, such as the one <c>AddOpenIdSignIn</c> in
/// <c>Meadowlark.Foundation.Web.SignIn</c> registers.
/// </summary>
/// <remarks>
/// Each registered implementation maps its endpoints when the session is mapped. A sign-in written as MVC controllers uses
/// <see cref="SessionSignInAttribute"/> instead. A service may also call <c>HttpContext.SignInAsync</c> from its own
/// endpoint.
/// </remarks>
public interface ISessionSignIn
{
    /// <summary>Maps the endpoints that sign a person in.</summary>
    /// <param name="session">The session's route group, such as <c>api/session</c>.</param>
    void MapEndpoints(RouteGroupBuilder session);
}
