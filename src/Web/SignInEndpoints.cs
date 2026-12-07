using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The endpoints under the session that sign a person in, as <c>AddOpenIdSignIn</c> registered: through the provider,
/// or, in development with none, by name.
/// </summary>
/// <remarks>
/// Static because it holds only the mapping and its handlers. They are left out of the OpenAPI document: the client
/// navigates to the one and the other exists only in development, so neither is an API call the document's types serve,
/// and the document stays the same in every environment.
/// </remarks>
internal static class SignInEndpoints
{
    /// <summary>The longest name the development sign-in takes.</summary>
    public const int MostNameLength = 100;

    /// <summary>What the development sign-in puts before the name to make the person's key, so it never looks like a provider's.</summary>
    public const string DevelopmentKeyPrefix = "development:";

    public static void Map(RouteGroupBuilder session, OpenIdSignIn signIn, ILogger logger)
    {
        switch (signIn.Way)
        {
            case SignInWay.OpenId:
                // Anonymous because it is how a person without a session gets one.
                session.MapGet("sign-in", Challenge)
                    .AllowAnonymous()
                    .RequireRateLimiting(RateLimits.SignIn)
                    .ExcludeFromDescription();
                break;
            case SignInWay.Development:
                // Anonymous because it is how a person without a session gets one; the GET says it is on, for the client.
                session.MapGet("development", () => TypedResults.NoContent()).AllowAnonymous().ExcludeFromDescription();
                session.MapPost("development", SignInByNameAsync)
                    .AllowAnonymous()
                    .RequireRateLimiting(RateLimits.SignIn)
                    .ExcludeFromDescription();
                WebLog.DevelopmentSignIn(logger, "the session's development endpoint");
                break;
            case SignInWay.None:
                break;
        }
    }

    /// <summary>
    /// Sends the browser to the provider, to come back to <paramref name="returnUrl"/>, a place on this site, or its root.
    /// A place on another site is refused, so no link can use this site's sign-in to send someone elsewhere.
    /// </summary>
    private static Results<ChallengeHttpResult, ValidationProblem> Challenge(string? returnUrl)
    {
        var place = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
        if (!OwnPlace.Is(place))
        {
            return Problems.Invalid(("returnUrl", "notOwnPlace"));
        }

        return TypedResults.Challenge(new AuthenticationProperties { RedirectUri = place }, [OpenIdConnectDefaults.AuthenticationScheme]);
    }

    /// <summary>
    /// Signs in the person named, with a key made from the name, so the same name is the same person each time. Ends any
    /// session the browser held first, so the new one has a new key.
    /// </summary>
    private static async Task<Results<Ok<SessionEndpointExtensions.SessionAnswer>, ValidationProblem>> SignInByNameAsync(
        DevelopmentSignInRequest request,
        HttpContext context)
    {
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            return Problems.Invalid(("name", "required"));
        }

        if (name.Length > MostNameLength)
        {
            return Problems.Invalid(("name", "tooLong"));
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, DevelopmentKeyPrefix + name), new Claim(ClaimTypes.Name, name)],
            "Development",
            ClaimTypes.Name,
            ClaimTypes.Role);
        if (context.User.Identity?.IsAuthenticated is true)
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }

        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity)).ConfigureAwait(false);
        return TypedResults.Ok(new SessionEndpointExtensions.SessionAnswer(name));
    }

    /// <summary>The name a person signs in as in development.</summary>
    internal sealed record DevelopmentSignInRequest(string? Name);
}
