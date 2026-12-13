using Meadowlark.Foundation.Hosting;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>
/// The OpenID Connect provider people sign in through, bound from the <c>SignIn:OpenId</c> section. With no
/// <see cref="Authority"/>, development signs people in by name instead, and anywhere else the start stops.
/// </summary>
public sealed record OpenIdSignInSettings
{
    internal const string SectionName = "SignIn:OpenId";

    /// <summary>
    /// The provider's address, whose <c>/.well-known/openid-configuration</c> says where to send people and fetch keys,
    /// such as <c>https://login.microsoftonline.com/&lt;tenant&gt;/v2.0</c>. HTTPS outside development; unset, only
    /// development starts, with its own sign-in by name.
    /// </summary>
    public Uri? Authority { get; init; }

    /// <summary>The client ID the provider gave the service; needed when <see cref="Authority"/> is set.</summary>
    public string? ClientId { get; init; }

    /// <summary>
    /// The secret the provider gave the service, for a provider that requires one. Keep it in a secret store or the
    /// environment, never in a tracked file; it is left out of <see cref="ToString"/>.
    /// </summary>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// The claim of the provider's ID token that holds the name to show, <c>name</c> unless set. When the token lacks it,
    /// the person has no name unless <see cref="FallbackNameClaim"/> names another claim.
    /// </summary>
    public string NameClaim { get; init; } = "name";

    /// <summary>
    /// The claim to show as the name when the ID token lacks <see cref="NameClaim"/>, such as <c>preferred_username</c>.
    /// Unset, the person has no name. The session cookie, <c>GET /api/session</c> and the client's page all show this
    /// name, and providers such as Microsoft Entra External ID put the person's email in <c>preferred_username</c>, so
    /// name it only where showing that is wanted.
    /// </summary>
    public string? FallbackNameClaim { get; init; }

    /// <summary>
    /// The claim of the provider's ID token that holds the person's roles, such as <c>roles</c> for Microsoft Entra ID's
    /// app roles; each of its values is kept in the session as a <c>Role</c> claim. Unset, no role comes from the provider.
    /// </summary>
    public string? RoleClaim { get; init; }

    /// <summary>
    /// The path on this site the provider sends the browser back to after sign-in, which the provider must have as a
    /// redirect URI: <c>/signin-oidc</c>, ASP.NET's, unless set, such as <c>/api/auth/callback</c> for a provider whose
    /// registration has that, or so a client's development server sends it on with the rest of <c>/api</c>.
    /// </summary>
    public string CallbackPath { get; init; } = "/signin-oidc";

    /// <summary>Whether people sign in through the provider, rather than by name in development.</summary>
    internal bool HasProvider => Authority is not null;

    /// <summary>
    /// Records what is wrong with the settings: no provider outside development; a provider with no client ID or name
    /// claim; or its address not absolute, or not HTTPS outside development.
    /// </summary>
    /// <param name="check">The check of the <c>SignIn:OpenId</c> section.</param>
    /// <param name="development">Whether the host runs in development, where a provider over plain HTTP is allowed.</param>
    /// <param name="documentBuild">Whether this is the build that writes the API's OpenAPI document, which signs no one in.</param>
    internal void Check(SettingsCheck check, bool development, bool documentBuild)
    {
        if (Authority is null)
        {
            check.Require(
                development || documentBuild,
                nameof(Authority),
                $"the provider's address, with {SectionName}:{nameof(ClientId)}, and {SectionName}:{nameof(ClientSecret)} if the provider gave one; "
                + "unset, no one could sign in, as only development signs people in by name without them");
            return;
        }

        check
            .Require(
                Authority.IsAbsoluteUri && (Authority.Scheme == Uri.UriSchemeHttps || (development && Authority.Scheme == Uri.UriSchemeHttp)),
                nameof(Authority),
                $"the provider's absolute HTTPS address{(development ? ", or HTTP in development" : string.Empty)}; it is '{Authority.OriginalString}'")
            .Require(!string.IsNullOrWhiteSpace(ClientId), nameof(ClientId), $"the client ID the provider at {Authority} gave the service; it is not set")
            .Require(!string.IsNullOrWhiteSpace(NameClaim), nameof(NameClaim), "the claim that holds the name to show, such as name; it is empty")
            .Require(
                CallbackPath.Length > 1 && CallbackPath[0] == '/' && !CallbackPath.Contains('?', StringComparison.Ordinal),
                nameof(CallbackPath),
                $"a path on this site, such as /signin-oidc; it is '{CallbackPath}'");
    }

    /// <summary>
    /// Sets the provider's options: the authorization code flow with PKCE, its answer in the query, the session cookie
    /// signing the person in, and no tokens kept, as the session needs none of them.
    /// </summary>
    /// <remarks>
    /// The answer comes back in the query, not as <c>form_post</c>, because that would be a cross-site POST, which the
    /// cross-site guard refuses before any sign-in sees it; a GET passes, as a link from another site does.
    /// </remarks>
    internal void ApplyTo(OpenIdConnectOptions options, bool development)
    {
        options.Authority = Authority?.OriginalString;
        options.ClientId = ClientId;
        options.ClientSecret = ClientSecret;
        options.CallbackPath = CallbackPath;
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.Scope.Clear();
        options.Scope.Add(OpenIdConnectScope.OpenId);
        options.Scope.Add("profile");
        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.RequireHttpsMetadata = !development;
        options.TokenValidationParameters.NameClaimType = ClaimTypes.Name;
        options.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
    }

    /// <summary>
    /// Sets the events the package needs, around any a service set itself: the person signed in is their <c>sub</c> as
    /// <see cref="ClaimTypes.NameIdentifier"/> and their name as <see cref="ClaimTypes.Name"/>, before a service's
    /// <c>OnTokenValidated</c> runs; a session the browser already held ends before the new one starts, after a service's
    /// <c>OnTicketReceived</c>, unless that answered the request itself; and a sign-in that failed at the provider, or on the way back, is logged and sent back
    /// to the place it started from, signed out, unless a service's <c>OnRemoteFailure</c> answered it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The service set <c>EventsType</c>, which would skip these.</exception>
    internal void ApplyEventsTo(OpenIdConnectOptions options, ILogger logger)
    {
        if (options.EventsType is not null)
        {
            throw new InvalidOperationException(
                "Set the OpenID Connect events on options.Events, not options.EventsType, which would skip the package's own: "
                + "the person's key and name, and a failed sign-in sent back to the client.");
        }

        var tokenValidated = options.Events.OnTokenValidated;
        options.Events.OnTokenValidated = async context =>
        {
            KeepKeyAndName(context);
            if (context.Result is null)
            {
                await tokenValidated(context).ConfigureAwait(false);
            }
        };

        var ticketReceived = options.Events.OnTicketReceived;
        options.Events.OnTicketReceived = async context =>
        {
            await ticketReceived(context).ConfigureAwait(false);
            if (context.Result is null)
            {
                await EndSessionHeldAsync(context.HttpContext).ConfigureAwait(false);
            }
        };

        var remoteFailure = options.Events.OnRemoteFailure;
        options.Events.OnRemoteFailure = async context =>
        {
            await remoteFailure(context).ConfigureAwait(false);
            if (context.Result is not null)
            {
                return;
            }

            SignInLog.OpenIdSignInFailed(logger, context.Failure?.Message ?? "no reason given");
            context.Response.Redirect(context.Properties?.RedirectUri is { } place && OwnPlace.Is(place) ? place : "/");
            context.HandleResponse();
        };
    }

    /// <summary>
    /// Replaces the provider's claims with the two every slice reads, and the roles <see cref="RoleClaim"/> names, so the
    /// session holds no more of the person than it uses. A token with no <c>sub</c> fails, as the person would have no key.
    /// </summary>
    internal void KeepKeyAndName(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var subject = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (principal is null || string.IsNullOrEmpty(subject))
        {
            context.Fail("The provider's ID token has no sub claim, so the person has no key to keep their data under.");
            return;
        }

        var name = principal.FindFirst(NameClaim)?.Value;
        if (string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(FallbackNameClaim))
        {
            name = principal.FindFirst(FallbackNameClaim)?.Value;
        }

        var identity = new ClaimsIdentity(
            principal.Identity?.AuthenticationType ?? OpenIdConnectDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, subject));
        if (!string.IsNullOrEmpty(name))
        {
            identity.AddClaim(new Claim(ClaimTypes.Name, name));
        }

        if (!string.IsNullOrEmpty(RoleClaim))
        {
            identity.AddClaims(principal.FindAll(RoleClaim)
                .Select(claim => claim.Value)
                .Where(role => !string.IsNullOrWhiteSpace(role))
                .Distinct(StringComparer.Ordinal)
                .Select(role => new Claim(ClaimTypes.Role, role)));
        }

        context.Principal = new ClaimsPrincipal(identity);
    }

    /// <summary>
    /// Ends the session the request carries, if any, so the sign-in that follows gets a new key.
    /// </summary>
    /// <remarks>
    /// With a session store, the cookie handler gives a session the request already carries to whoever signs in, under the
    /// same key, so a copy of the cookie someone took beforehand would become the new person's session. The cookie is
    /// Strict, but still comes with the provider's answer when the provider is on the same site. No one is signed in on
    /// the callback's own request, so this records no sign-out, and the person's other sessions go on.
    /// </remarks>
    private static async Task EndSessionHeldAsync(HttpContext context)
    {
        var session = context.RequestServices.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        if (session.Cookie.Name is { } cookie && context.Request.Cookies.ContainsKey(cookie))
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }
    }

    // The secret stays out of anything that prints the settings, such as a log of the options.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(Authority)} = {Authority}, {nameof(ClientId)} = {ClientId}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(ClientSecret)} = {(ClientSecret is null ? "not set" : "set")}, {nameof(NameClaim)} = {NameClaim}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(FallbackNameClaim)} = {FallbackNameClaim}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(RoleClaim)} = {RoleClaim}");
        return true;
    }
}
