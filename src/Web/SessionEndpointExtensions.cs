using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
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
    /// Maps <paramref name="pattern"/>, such as <c>api/session</c>: GET answers who is signed in, as <c>{ "name": ... }</c>,
    /// or 401; DELETE ends the session and answers 204, whether or not there was one. Signing in is the app's own, by
    /// <c>HttpContext.SignInAsync</c> with a principal from its own check of who the person is.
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
        session.MapGet(string.Empty, (HttpContext context) => TypedResults.Ok(new SessionAnswer(context.User.Identity?.Name)));

        // Anonymous because ending a session that has already ended, or lapsed, is no failure.
        session.MapDelete(string.Empty, SignOutAsync).AllowAnonymous();
        return endpoints;
    }

    private static async Task SignOutAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    /// <summary>Who is signed in, as the client reads it.</summary>
    internal sealed record SessionAnswer(string? Name);
}
