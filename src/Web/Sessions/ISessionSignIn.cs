using Microsoft.AspNetCore.Routing;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// A way of signing people in that maps its own endpoints under the session, such as the provider's sign-in that
/// <c>AddOpenIdSignIn</c> in <c>Meadowlark.Foundation.Web.SignIn</c> registers. <c>MapSession</c> asks each one
/// registered to map its endpoints. A sign-in written as MVC controllers takes <see cref="SessionSignInAttribute"/>
/// instead.
/// </summary>
public interface ISessionSignIn
{
    /// <summary>Maps the endpoints that sign a person in, on <paramref name="session"/>, the session's group.</summary>
    /// <param name="session">The group <c>MapSession</c> mapped, such as <c>api/session</c>.</param>
    void MapEndpoints(RouteGroupBuilder session);
}
