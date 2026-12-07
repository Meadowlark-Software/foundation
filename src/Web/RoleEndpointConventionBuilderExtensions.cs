using Microsoft.AspNetCore.Builder;

namespace Meadowlark.Foundation.Web;

/// <summary>Lets only people with a role reach an endpoint or a group.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class RoleEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Lets only a signed-in person with at least one of <paramref name="roles"/> reach the endpoints, such as
    /// <c>api.MapGroup("admin").RequireRole("admin")</c>. Anyone else signed in is answered 403, and no one signed in 401,
    /// each as a problem. Roles come from <c>AddPersonRoles</c>, or from the provider's <c>SignIn:OpenId:RoleClaim</c>.
    /// </summary>
    /// <exception cref="ArgumentException">No role is given, which would let no one in.</exception>
    public static TBuilder RequireRole<TBuilder>(this TBuilder builder, params string[] roles)
        where TBuilder : IEndpointConventionBuilder
    {
        if (roles.Length == 0 || roles.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("RequireRole needs at least one role, and no empty one.", nameof(roles));
        }

        return builder.RequireAuthorization(policy => policy.RequireAuthenticatedUser().RequireRole(roles));
    }
}
