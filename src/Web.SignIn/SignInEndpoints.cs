using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>
/// Provides the session endpoints that sign a person in, as <c>AddOpenIdSignIn</c> registered: through the provider, or,
/// in development with no provider, by name.
/// </summary>
/// <remarks>
/// The endpoints are excluded from the OpenAPI document: the client navigates to one, and the other exists only in
/// development, so the document stays the same in every environment.
/// </remarks>
internal sealed class SignInEndpoints : ISessionSignIn
{
    /// <summary>Represents the maximum length of a name in the development sign-in.</summary>
    public const int MostNameLength = 100;

    /// <summary>Represents the prefix of a development sign-in's key, so it never matches a provider's.</summary>
    public const string DevelopmentKeyPrefix = "development:";

    private readonly OpenIdSignIn _signIn;

    private readonly ILogger<SignInEndpoints> _logger;

    public SignInEndpoints(OpenIdSignIn signIn, ILogger<SignInEndpoints> logger)
    {
        _signIn = signIn;
        _logger = logger;
    }

    public void MapEndpoints(RouteGroupBuilder session)
    {
        switch (_signIn.Way)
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
                // Only for this machine: a host started as Development by mistake, somewhere others can reach, must not
                // let them sign in as anyone.
                session.MapGet("development", () => TypedResults.NoContent())
                    .AllowAnonymous()
                    .AddEndpointFilter(OnlyFromThisMachine)
                    .ExcludeFromDescription();
                session.MapPost("development", SignInByNameAsync)
                    .AllowAnonymous()
                    .AddEndpointFilter(OnlyFromThisMachine)
                    .RequireRateLimiting(RateLimits.SignIn)
                    .ExcludeFromDescription();
                SignInLog.DevelopmentSignIn(_logger, "the session's development endpoint");
                break;
            case SignInWay.None:
                break;
        }
    }

    /// <summary>
    /// Returns 404, as if the endpoint did not exist, unless the request comes from a loopback address, such as the
    /// client's development server.
    /// </summary>
    /// <remarks>
    /// The address is the one <c>UseTransportSecurity</c> took from a trusted proxy, so a header a browser set cannot claim
    /// to be local.
    /// </remarks>
    private static ValueTask<object?> OnlyFromThisMachine(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next) =>
        invocation.HttpContext.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address)
            ? next(invocation)
            : ValueTask.FromResult<object?>(TypedResults.NotFound());

    /// <summary>
    /// Redirects the browser to the provider, to return to <paramref name="returnUrl"/> on this site, or to its root.
    /// </summary>
    /// <remarks>An address on another site is rejected, so no link can use this sign-in to redirect someone elsewhere.</remarks>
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
    /// Signs in the named person, with a key derived from the name, so the same name is the same person each time.
    /// </summary>
    /// <remarks>It first ends any session the browser held, so the new one has a new key.</remarks>
    private static async Task<Results<Ok<SignedIn>, ValidationProblem>> SignInByNameAsync(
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
        // The roles are given on each request, so this one, which signs the person in, asks for them itself, and first:
        // when they cannot be found out, the PersonRolesUnavailableException is answered 503 with no session set.
        IReadOnlyCollection<string> roles = context.RequestServices.GetService<IPersonRoles>() is { } personRoles
            ? await personRoles.RolesOfAsync(DevelopmentKeyPrefix + name, context.RequestAborted).ConfigureAwait(false)
            : [];
        if (context.User.Identity?.IsAuthenticated is true)
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }

        var person = new ClaimsPrincipal(identity);
        await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, person).ConfigureAwait(false);
        return TypedResults.Ok(new SignedIn(name, [.. roles.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)])
        {
            Details = context.RequestServices.GetService<ISessionDetails>() is { } details
                ? await details.DetailsOfAsync(person, context.RequestAborted).ConfigureAwait(false)
                : null,
        });
    }

    /// <summary>Represents the body of a development sign-in.</summary>
    internal sealed record DevelopmentSignInRequest(string? Name);

    /// <summary>Represents the person who signed in and their roles, as <c>MapSession</c>'s GET returns them.</summary>
    internal sealed record SignedIn(string Name, IReadOnlyList<string> Roles)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public object? Details { get; init; }
    }
}
