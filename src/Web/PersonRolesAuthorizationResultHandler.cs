using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Answers 503 a request refused while its person's roles could not be found out, as <see cref="RolesUnavailableAnswer"/>
/// says, since a role they do have may be what was missing; every other result is ASP.NET's own.
/// </summary>
/// <remarks>
/// Any refusal of a signed-in person counts, not only <c>RequireRole</c>'s, so a policy or handler of the service's own
/// that reads roles is answered the same way; a refusal for some other reason is then a 503 too, until the roles are known.
/// </remarks>
internal sealed class PersonRolesAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _aspNet = new();

    public Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult) =>
        authorizeResult.Forbidden && context.Features.Get<PersonRolesUnavailable>() is { } unavailable
            ? RolesUnavailableAnswer.AnswerAsync(context, unavailable)
            : _aspNet.HandleAsync(next, context, policy, authorizeResult);
}
