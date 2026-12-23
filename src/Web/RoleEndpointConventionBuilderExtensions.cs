using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

// Static because extension methods must be.

/// <summary>Provides extension methods that restrict endpoints to people with a role.</summary>
public static class RoleEndpointConventionBuilderExtensions
{
    /// <summary>Requires a signed-in person with at least one of <paramref name="roles"/> to reach the endpoints.</summary>
    /// <typeparam name="TBuilder">The type of the endpoint convention builder.</typeparam>
    /// <param name="builder">The endpoints to restrict.</param>
    /// <param name="roles">The roles, any of which grants access.</param>
    /// <returns>The <paramref name="builder"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="roles"/> is empty or contains an empty role.</exception>
    /// <remarks>
    /// A signed-in person with none of the roles is answered 403, and a request with no one signed in is answered 401, each
    /// as a problem. Roles come from <c>AddPersonRoles</c> or the provider's
    /// <c>SignIn:OpenId:RoleClaim</c>.
    /// </remarks>
    public static TBuilder RequireRole<TBuilder>(this TBuilder builder, params string[] roles)
        where TBuilder : IEndpointConventionBuilder
    {
        if (roles.Length == 0 || roles.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("RequireRole needs at least one role, and no role can be empty or white space.", nameof(roles));
        }

        return builder.RequireAuthorization(policy => policy.RequireAuthenticatedUser().RequireRole(roles));
    }
}
