using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>Maps the endpoints through which the client learns whether its person is signed in, and signs them out.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class SessionEndpointExtensions
{
    /// <summary>Where <c>MapApi</c> maps the session, under the API's prefix.</summary>
    internal const string SessionSegment = "session";

    /// <summary>
    /// Maps <paramref name="pattern"/>, such as <c>api/session</c>: GET answers who is signed in, as
    /// <c>{ "name": ..., "roles": [...] }</c>, with the roles in order, or 401, or 503 when <c>AddPersonRoles</c>'s roles could
    /// not be found out, as <see cref="PersonRolesUnavailableException"/> says; DELETE ends the session and answers 204, whether or not there was one. Each
    /// <see cref="ISessionSignIn"/> registered maps its own endpoints under it: with <c>AddOpenIdSignIn</c>, from
    /// <c>Meadowlark.Foundation.Web.SignIn</c>, <c>sign-in?returnUrl=/a/place</c>, which sends the browser to the
    /// provider and back to that place, or, in development with no provider, <c>development</c>, where a POST of
    /// <c>{ "name": ... }</c> signs that name in and a GET answers 204 to say it can. Without one, signing in is the app's own, by <c>HttpContext.SignInAsync</c> with a
    /// principal from its own check of who the person is.
    /// </summary>
    /// <exception cref="InvalidOperationException"><c>AddCookieSignIn</c> was not called.</exception>
    public static IEndpointRouteBuilder MapSession(this IEndpointRouteBuilder endpoints, string pattern)
    {
        // Without sign-in, GET would answer that no one is signed in, to everyone, and DELETE would fail.
        if (endpoints.ServiceProvider.GetService<SignInSettings>() is null)
        {
            throw new InvalidOperationException("MapSession needs the sign-in builder.AddCookieSignIn() registers; call it before builder.Build().");
        }

        var session = endpoints.MapGroup(pattern);
        // a lambda, not the method itself, so the OpenAPI document tags it with the app's name, as its other endpoints
        session.MapGet(string.Empty, (HttpContext context) => Answer(context));

        // Anonymous because ending a session that has already ended, or lapsed, is no failure.
        session.MapDelete(string.Empty, SignOutAsync).AllowAnonymous();
        foreach (var signIn in endpoints.ServiceProvider.GetServices<ISessionSignIn>())
        {
            signIn.MapEndpoints(session);
        }

        return endpoints;
    }

    private static Results<Ok<SessionAnswer>, ProblemHttpResult> Answer(HttpContext context) =>
        context.Features.Get<PersonRolesUnavailable>() is { } unavailable
            ? TypedResults.Problem(RolesUnavailableAnswer.Problem(context, unavailable))
            : TypedResults.Ok(new SessionAnswer(context.User.Identity?.Name, PersonRolesTransformation.RolesOf(context.User)));

    private static async Task SignOutAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>Who is signed in, and the roles they have, as the client reads them.</summary>
    internal sealed record SessionAnswer(string? Name, IReadOnlyList<string> Roles);
}
