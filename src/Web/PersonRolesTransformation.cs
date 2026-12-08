using System.Security.Claims;
using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>Gives each request's signed-in person the roles <see cref="IPersonRoles"/> says they have, as <c>Role</c> claims.</summary>
/// <remarks>
/// The roles go on an identity of their own beside the session's, so the session cookie never holds them and a change
/// counts from the next request. ASP.NET may authenticate a request more than once; the roles are asked for once.
/// They are asked for only once routing has matched an endpoint that does not allow anonymous requests, so a page, a
/// sign-in or a 404 never waits on them; authentication runs after <c>UseRouting</c> for that, as ASP.NET's order has it.
/// When <see cref="IPersonRoles"/> throws <see cref="PersonRolesUnavailableException"/>, the person has no roles and the
/// request is marked with <see cref="PersonRolesUnavailable"/>, for authorization and the session to answer 503.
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

        IReadOnlyCollection<string> given;
        try
        {
            given = await _roles.RolesOfAsync(person, request.RequestAborted).ConfigureAwait(false);
        }
        catch (PersonRolesUnavailableException unavailable)
        {
            request.Features.Set(new PersonRolesUnavailable(unavailable.RetryAfter));
            given = [];
        }

        var withRoles = new ClaimsPrincipal(principal.Identities);
        withRoles.AddIdentity(new ClaimsIdentity(
            given.Distinct(StringComparer.Ordinal).Select(role => new Claim(ClaimTypes.Role, role)),
            AuthenticationType,
            ClaimTypes.Name,
            ClaimTypes.Role));
        return withRoles;
    }

    /// <summary>The roles <paramref name="principal"/> holds, in order, for the session's answer.</summary>
    internal static IReadOnlyList<string> RolesOf(ClaimsPrincipal principal) =>
        [.. principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
