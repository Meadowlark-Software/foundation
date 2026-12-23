using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Sessions;

// Static because extension methods must be.

/// <summary>Provides extension methods that map the session endpoints, which return the signed-in person and sign out.</summary>
internal static class SessionEndpointExtensions
{
    /// <summary>The segment under the API's prefix at which <c>MapApi</c> maps the session.</summary>
    internal const string SessionSegment = "session";

    /// <summary>
    /// Maps the session at <paramref name="pattern"/>, such as <c>api/session</c>, and the endpoints of each registered
    /// <see cref="ISessionSignIn"/> under it.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>AddCookieSignIn</c> was not called.</exception>
    /// <remarks>
    /// GET returns <c>{ "name": ..., "roles": [...] }</c>, with sorted roles and <c>"details"</c> from an
    /// <see cref="ISessionDetails"/> if registered; or 401; or 503 when a <see cref="PersonRolesUnavailableException"/> is
    /// thrown. DELETE ends the session, if any, and returns 204. The OpenAPI document tags both <c>Session</c>.
    /// </remarks>
    internal static IEndpointRouteBuilder MapSession(this IEndpointRouteBuilder endpoints, string pattern)
    {
        // Without sign-in, GET would answer that no one is signed in, to everyone, and DELETE would fail.
        if (endpoints.ServiceProvider.GetService<SignInSettings>() is null)
        {
            throw new InvalidOperationException("MapSession needs the services that builder.AddCookieSignIn() registers. Call it before builder.Build().");
        }

        // ASP.NET otherwise tags these endpoints with the name of the app's assembly in the OpenAPI document.
        var session = endpoints.MapGroup(pattern).WithTags("Session");
        // Two parameters, so the handler is not taken for a RequestDelegate, whose result would be dropped.
        session.MapGet(string.Empty, async (System.Security.Claims.ClaimsPrincipal person, HttpContext context) => TypedResults.Ok(
            new SessionAnswer(person.Identity?.Name, PersonRolesTransformation.RolesOf(person))
            {
                Details = await DetailsOfAsync(context, person).ConfigureAwait(false),
            }));

        // Anonymous because ending a session that has already ended or expired is not an error.
        session.MapDelete(string.Empty, SignOutAsync).AllowAnonymous();
        foreach (var signIn in endpoints.ServiceProvider.GetServices<ISessionSignIn>())
        {
            signIn.MapEndpoints(session);
        }

        return endpoints;
    }

    private static async Task SignOutAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>
    /// Gets the details of <paramref name="person"/> from the app's <see cref="ISessionDetails"/>, or <see langword="null"/>
    /// if none is registered.
    /// </summary>
    private static ValueTask<object?> DetailsOfAsync(HttpContext context, System.Security.Claims.ClaimsPrincipal person) =>
        context.RequestServices.GetService<ISessionDetails>() is { } details
            ? details.DetailsOfAsync(person, context.RequestAborted)
            : ValueTask.FromResult<object?>(null);

    /// <summary>Represents the session response: the signed-in person's name, roles, and details.</summary>
    /// <remarks>
    /// <see cref="Details"/> is a property, not a parameter, so the document does not mark it required. It is omitted when
    /// <see langword="null"/>.
    /// </remarks>
    internal sealed record SessionAnswer(string? Name, IReadOnlyList<string> Roles)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public object? Details { get; init; }
    }
}
