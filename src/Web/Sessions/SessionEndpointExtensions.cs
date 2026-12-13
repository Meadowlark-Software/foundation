using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Maps the endpoints through which the client learns whether its person is signed in, and signs them out.</summary>
/// <remarks>Static because extension methods must be.</remarks>
internal static class SessionEndpointExtensions
{
    /// <summary>Where <c>MapApi</c> maps the session, under the API's prefix.</summary>
    internal const string SessionSegment = "session";

    /// <summary>
    /// Maps <paramref name="pattern"/>, such as <c>api/session</c>: GET answers who is signed in, as
    /// <c>{ "name": ..., "roles": [...] }</c>, with the roles in order, or 401, or 503 when <c>AddPersonRoles</c>'s roles could
    /// not be found out, as <see cref="PersonRolesUnavailableException"/> says, with <c>"details"</c> beside them when the app
    /// registered an <see cref="ISessionDetails"/> with <c>AddSessionDetails</c>; DELETE ends the session and answers 204, whether or not there was one. Each
    /// <see cref="ISessionSignIn"/> registered maps its own endpoints under it: with <c>AddOpenIdSignIn</c>, from
    /// <c>Meadowlark.Foundation.Web.SignIn</c>, <c>sign-in?returnUrl=/a/place</c>, which sends the browser to the
    /// provider and back to that place, or, in development with no provider, <c>development</c>, where a POST of
    /// <c>{ "name": ... }</c> signs that name in and a GET answers 204 to say it can. Without one, signing in is the app's own, by <c>HttpContext.SignInAsync</c> with a
    /// principal from its own check of who the person is.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>AddCookieSignIn</c> was not called.</exception>
    internal static IEndpointRouteBuilder MapSession(this IEndpointRouteBuilder endpoints, string pattern)
    {
        // Without sign-in, GET would answer that no one is signed in, to everyone, and DELETE would fail.
        if (endpoints.ServiceProvider.GetService<SignInSettings>() is null)
        {
            throw new InvalidOperationException("MapSession needs the sign-in builder.AddCookieSignIn() registers; call it before builder.Build().");
        }

        var session = endpoints.MapGroup(pattern);
        // Two parameters, so the handler is not taken for a RequestDelegate, whose result would be dropped.
        session.MapGet(string.Empty, async (System.Security.Claims.ClaimsPrincipal person, HttpContext context) => TypedResults.Ok(
            new SessionAnswer(person.Identity?.Name, PersonRolesTransformation.RolesOf(person))
            {
                Details = await DetailsOfAsync(context, person).ConfigureAwait(false),
            }));

        // Anonymous because ending a session that has already ended, or lapsed, is no failure.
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

    /// <summary>What the app's <see cref="ISessionDetails"/> says of <paramref name="person"/>, or null when it registered none.</summary>
    private static ValueTask<object?> DetailsOfAsync(HttpContext context, System.Security.Claims.ClaimsPrincipal person) =>
        context.RequestServices.GetService<ISessionDetails>() is { } details
            ? details.DetailsOfAsync(person, context.RequestAborted)
            : ValueTask.FromResult<object?>(null);

    /// <summary>Who is signed in, the roles they have and the app's details of them, as the client reads them.</summary>
    /// <remarks><see cref="Details"/> is a property, not a parameter, so the API's document does not call it required: it is left out when null.</remarks>
    internal sealed record SessionAnswer(string? Name, IReadOnlyList<string> Roles)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public object? Details { get; init; }
    }
}
