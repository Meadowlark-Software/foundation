using System.Net;
using System.Security.Claims;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>
/// Provides the session endpoints that sign a person in, through the provider or, in development with no provider, by
/// name.
/// </summary>
/// <remarks>
/// The endpoints are excluded from the OpenAPI document, because the client navigates to one instead of calling it, and
/// the other exists only in development.
/// </remarks>
internal sealed class SignInEndpoints : ISessionSignIn
{
    /// <summary>Represents the maximum length of a name in the development sign-in.</summary>
    public const int MostNameLength = 100;

    /// <summary>Represents the prefix of a development sign-in's key, which keeps it distinct from a provider's.</summary>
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
                // Anonymous because a person has no session until they sign in.
                session.MapGet("sign-in", ChallengeAsync)
                    .AllowAnonymous()
                    .RequireRateLimiting(RateLimits.SignIn)
                    .WithMetadata(new ProviderSignIn())
                    .ExcludeFromDescription();
                break;
            case SignInWay.Development:
                // Anonymous because a person has no session until they sign in. The GET tells the client that the endpoint
                // exists. Only this machine can use it, because a host started as Development by mistake, where others can
                // reach it, must not let them sign in as anyone.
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
    /// <c>UseTransportSecurity</c> accepts a forwarded address only from a trusted proxy, so a client cannot claim a loopback
    /// address in a header.
    /// </remarks>
    private static ValueTask<object?> OnlyFromThisMachine(EndpointFilterInvocationContext invocation, EndpointFilterDelegate next) =>
        invocation.HttpContext.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address)
            ? next(invocation)
            : ValueTask.FromResult<object?>(TypedResults.NotFound());

    /// <summary>
    /// Redirects the browser to the provider, to return to <paramref name="returnUrl"/> on this site, or to the root if it
    /// is empty.
    /// </summary>
    /// <remarks>
    /// An address on another site is rejected, so that a link cannot use this sign-in as an open redirect. If the provider
    /// cannot be reached for its metadata, the browser is sent back signed out.
    /// </remarks>
    private async Task<Results<EmptyHttpResult, ValidationProblem>> ChallengeAsync(string? returnUrl, HttpContext context)
    {
        var place = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
        if (!OwnPlace.Is(place))
        {
            return Problems.Invalid(("returnUrl", "notOwnPlace"));
        }

        try
        {
            await context.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme, new AuthenticationProperties { RedirectUri = place }).ConfigureAwait(false);
        }
        catch (InvalidOperationException exception) when (!context.Response.HasStarted && SignInFailure.TrySendBack(context, place))
        {
            SignInLog.OpenIdSignInFailed(_logger, exception.Message);
        }

        return TypedResults.Empty;
    }

    /// <summary>
    /// Wraps the answer to a request over a rate limit, so that a browser opening the sign-in endpoint is sent back instead of
    /// shown the 429.
    /// </summary>
    internal static void SendBackWhenLimited(RateLimiterOptions options)
    {
        var rejected = options.OnRejected;
        options.OnRejected = (context, cancellationToken) =>
            context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<ProviderSignIn>() is not null
            && SignInFailure.TrySendBack(context.HttpContext, context.HttpContext.Request.Query["returnUrl"])
                ? ValueTask.CompletedTask
                : rejected?.Invoke(context, cancellationToken) ?? ValueTask.CompletedTask;
    }

    /// <summary>
    /// Signs in the named person, with a key derived from the name, so that the same name is always the same person.
    /// </summary>
    /// <remarks>Any session the browser held ends first, so that the new one has a new key.</remarks>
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
        // Roles are added to a signed-in request, which this one is not yet, so it gets them itself. It does so before
        // signing in, so that a PersonRolesUnavailableException is answered 503 with no session set.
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

    /// <summary>Marks the endpoint that sends the browser to the provider.</summary>
    private sealed class ProviderSignIn;

    /// <summary>Represents the body of a development sign-in.</summary>
    internal sealed record DevelopmentSignInRequest(string? Name);

    /// <summary>Represents the person who signed in and their roles, as <c>MapSession</c>'s GET returns them.</summary>
    /// <remarks>A copy, because that type is internal to the Web package. <c>ClientContractTests</c> holds the answers equal.</remarks>
    internal sealed record SignedIn(string Name, IReadOnlyList<string> Roles)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public object? Details { get; init; }
    }
}
