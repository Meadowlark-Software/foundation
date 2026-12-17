using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Adds the roles from <see cref="IPersonRoles"/> to each request's signed-in person as <c>Role</c> claims.</summary>
/// <remarks>
/// The roles go on a separate identity, so the session cookie never holds them. They are fetched once per request, and
/// only for an endpoint that does not allow anonymous requests, so authentication must follow <c>UseRouting</c>. A
/// <see cref="PersonRolesUnavailableException"/> ends the request, and <see cref="ServiceUnavailableHandler"/> answers it
/// 503.
/// </remarks>
internal sealed class PersonRolesTransformation : IClaimsTransformation
{
    internal const string AuthenticationType = "PersonRoles";

    private readonly IPersonRoles _roles;
    private readonly IHttpContextAccessor _requests;

    public PersonRolesTransformation(IPersonRoles roles, IHttpContextAccessor requests)
    {
        _roles = roles;
        _requests = requests;
    }

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated is not true
            || principal.Identities.Any(identity => identity.AuthenticationType == AuthenticationType)
            || principal.PersonKey() is not { } person)
        {
            return principal;
        }

        var request = _requests.HttpContext;
        if (request?.GetEndpoint() is not { } endpoint || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return principal;
        }

        // PersonRolesUnavailableException goes on, for ServiceUnavailableHandler to answer 503 before authorization.
        var given = await _roles.RolesOfAsync(person, request.RequestAborted).ConfigureAwait(false);

        var withRoles = new ClaimsPrincipal(principal.Identities);
        withRoles.AddIdentity(new ClaimsIdentity(
            given.Distinct(StringComparer.Ordinal).Select(role => new Claim(ClaimTypes.Role, role)),
            AuthenticationType,
            ClaimTypes.Name,
            ClaimTypes.Role));
        return withRoles;
    }

    /// <summary>Gets the distinct roles of <paramref name="principal"/>, sorted, for the session response.</summary>
    internal static IReadOnlyList<string> RolesOf(ClaimsPrincipal principal) =>
        [.. principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
