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
/// The endpoints under the session that sign a person in, as <c>AddOpenIdSignIn</c> registered: through the provider,
/// or, in development with none, by name.
/// </summary>
/// <remarks>
/// The endpoints are left out of the OpenAPI document: the client
/// navigates to the one and the other exists only in development, so neither is an API call the document's types serve,
/// and the document stays the same in every environment.
/// </remarks>
internal sealed class SignInEndpoints : ISessionSignIn
{
    /// <summary>The longest name the development sign-in takes.</summary>
    public const int MostNameLength = 100;

    /// <summary>What the development sign-in puts before the name to make the person's key, so it never looks like a provider's.</summary>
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
    /// Answers 404, as if the endpoint were not there, unless the request comes from a loopback address: the browser on this
    /// machine, or the client's development server on it. The address is the one <c>UseTransportSecurity</c> took from
    /// a listed proxy, so a header a browser wrote cannot claim to be local.
    /// </summary>
    private static ValueTask<object?> OnlyFromThisMachine(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next) =>
        invocation.HttpContext.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address)
            ? next(invocation)
            : ValueTask.FromResult<object?>(TypedResults.NotFound());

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

    /// <summary>The name a person signs in as in development.</summary>
    internal sealed record DevelopmentSignInRequest(string? Name);

    /// <summary>Who signed in, and the roles they have, as <c>MapSession</c>'s GET answers them.</summary>
    internal sealed record SignedIn(string Name, IReadOnlyList<string> Roles)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public object? Details { get; init; }
    }
}
