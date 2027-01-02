using Meadowlark.Foundation.Hosting;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Meadowlark.Foundation.Web.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Meadowlark.Foundation.Web.SignIn;

/// <summary>
/// Represents the settings of the OpenID Connect provider people sign in through, bound from the <c>SignIn:OpenId</c>
/// section.
/// </summary>
/// <remarks>
/// With no <see cref="Authority"/>, development signs people in by name instead, and any other environment fails to
/// start.
/// </remarks>
public sealed record OpenIdSignInSettings
{
    internal const string SectionName = "SignIn:OpenId";

    // Marks a request whose answer from the provider has been counted against the limit.
    private const string CountedKey = "Meadowlark.Foundation.Web.SignIn.Counted";

    /// <summary>
    /// The session property that holds the verified email address that <see cref="AllowedPeople"/> let the person in by, so
    /// that each request can check it again. It is not a claim, so no endpoint returns it.
    /// </summary>
    internal const string AllowedEmailItem = "allowed-email";

    /// <summary>
    /// Gets the provider's address, which serves <c>/.well-known/openid-configuration</c>, such as
    /// <c>https://login.microsoftonline.com/&lt;tenant&gt;/v2.0</c>.
    /// </summary>
    /// <remarks>
    /// It must be HTTPS outside development. If it is not set, the app starts only in development, with sign-in by name.
    /// </remarks>
    public Uri? Authority { get; init; }

    /// <summary>Gets the client ID the provider issued to the service. It is required if <see cref="Authority"/> is set.</summary>
    public string? ClientId { get; init; }

    /// <summary>Gets the client secret the provider issued to the service, for a provider that requires one.</summary>
    /// <remarks>
    /// Keep it in a secret store or the environment, never in a tracked file. It is omitted from <see cref="ToString"/>.
    /// </remarks>
    public string? ClientSecret { get; init; }

    /// <summary>
    /// Gets the ID token claim that holds the person's display name. The default is <c>name</c>.
    /// </summary>
    /// <remarks>If the token lacks it, the claim <see cref="FallbackNameClaim"/> names is used.</remarks>
    public string NameClaim { get; init; } = "name";

    /// <summary>
    /// Gets the claim to use as the name if the ID token lacks <see cref="NameClaim"/>, such as <c>preferred_username</c>.
    /// The default is <see langword="null"/>, which leaves the person with no name.
    /// </summary>
    /// <remarks>
    /// The name is stored in the session, returned by <c>GET /api/session</c>, and shown by the client. Providers such as
    /// Microsoft Entra External ID put the person's email address in <c>preferred_username</c>, so use that claim only
    /// where showing the address is acceptable.
    /// </remarks>
    public string? FallbackNameClaim { get; init; }

    /// <summary>
    /// Gets the ID token claim that holds the person's roles, such as <c>roles</c> for Microsoft Entra ID app roles. The
    /// default is <see langword="null"/>, which takes no roles from the provider.
    /// </summary>
    /// <remarks>Each value is kept in the session as a <c>Role</c> claim.</remarks>
    public string? RoleClaim { get; init; }

    /// <summary>
    /// Gets the path on this site that the provider redirects the browser to after sign-in. The default is
    /// <c>/signin-oidc</c>.
    /// </summary>
    /// <remarks>
    /// The provider must list it as a redirect URI. A path under the API's prefix, such as <c>/api/auth/callback</c>,
    /// lets a client's development server proxy it with the rest of <c>/api</c>.
    /// </remarks>
    public string CallbackPath { get; init; } = "/signin-oidc";

    /// <summary>
    /// Gets the people who may sign in through the provider, each an email address or the provider's <c>sub</c>. The
    /// default is <see langword="null"/>, which lets in everyone the provider signs in.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An entry that contains <c>@</c> is an email address, compared without regard to case. It counts only if the ID token's
    /// <c>email_verified</c> is <see langword="true"/>, and listing one requests the <c>email</c> scope. For a provider that
    /// does not send <c>email_verified</c>, such as Microsoft Entra ID, list the <c>sub</c>, which the log gives when
    /// someone is refused. Any other entry is a <c>sub</c>, compared exactly; a <c>sub</c> that
    /// contains <c>@</c> cannot be listed.
    /// </para>
    /// <para>
    /// The list is read at startup and checked at sign-in and on each request, so a person taken off it loses their
    /// sessions once the app restarts. It applies to every session, including one the service signs in another way. A session
    /// that began before its person's email address was listed ends, and they sign in again.
    /// </para>
    /// <para>
    /// Outside development, an empty list stops the app from starting; in development it lets no one in. The list does not
    /// apply to sign-in by name. It is omitted from <see cref="ToString"/>.
    /// </para>
    /// </remarks>
    public IReadOnlyList<string>? AllowedPeople { get; init; }

    /// <summary>Gets a value indicating whether people sign in through the provider, rather than by name in development.</summary>
    internal bool HasProvider => Authority is not null;

    /// <summary>
    /// Binds the <c>SignIn:OpenId</c> section, with an empty list for an <see cref="AllowedPeople"/> that is set but empty.
    /// </summary>
    /// <remarks>
    /// Binding leaves the property <see langword="null"/>, which lets everyone in, for an empty list and an empty value.
    /// <see cref="SettingsCheck.RejectUnknownKeys{TSettings}"/> records a single value as a problem.
    /// </remarks>
    internal static OpenIdSignInSettings Bind(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var settings = PlainSettings.Bind<OpenIdSignInSettings>(configuration, SectionName);
        return settings.AllowedPeople is null
            && string.IsNullOrEmpty(section[nameof(AllowedPeople)])
            && section.GetChildren().Any(child => string.Equals(child.Key, nameof(AllowedPeople), StringComparison.OrdinalIgnoreCase))
                ? settings with { AllowedPeople = [] }
                : settings;
    }

    /// <summary>
    /// Records each problem with the settings: no provider outside development; or a provider whose address is not absolute
    /// or, outside development, not HTTPS, or that has no client ID, no name claim, or a callback path not on this site,
    /// or a list of allowed people that has a blank or padded entry or, outside development, is empty.
    /// </summary>
    /// <param name="check">The check of the <c>SignIn:OpenId</c> section.</param>
    /// <param name="development">Whether the host runs in development, where a provider over HTTP is allowed.</param>
    /// <param name="documentBuild">Whether this is the build that writes the API's OpenAPI document, which signs no one in.</param>
    internal void Check(SettingsCheck check, bool development, bool documentBuild)
    {
        if (Authority is null)
        {
            check.Require(
                development || documentBuild,
                nameof(Authority),
                $"the provider's address, with {SectionName}:{nameof(ClientId)}, and {SectionName}:{nameof(ClientSecret)} if the provider issued one; "
                + "it is not set, and sign-in by name is available only in development");
            return;
        }

        check
            .Require(
                Authority.IsAbsoluteUri && (Authority.Scheme == Uri.UriSchemeHttps || (development && Authority.Scheme == Uri.UriSchemeHttp)),
                nameof(Authority),
                $"the provider's absolute HTTPS address{(development ? ", or HTTP in development" : string.Empty)}; it is '{Authority.OriginalString}'")
            .Require(!string.IsNullOrWhiteSpace(ClientId), nameof(ClientId), $"the client ID the provider at {Authority} issued to the service; it is not set")
            .Require(!string.IsNullOrWhiteSpace(NameClaim), nameof(NameClaim), "the claim that holds the person's display name, such as name; it is empty")
            .Require(
                CallbackPath.Length > 1 && CallbackPath[0] == '/' && !CallbackPath.Contains('?', StringComparison.Ordinal),
                nameof(CallbackPath),
                $"a path on this site, such as /signin-oidc; it is '{CallbackPath}'")
            .Require(
                development || AllowedPeople is not { Count: 0 },
                nameof(AllowedPeople),
                "at least one email address or sub, or not set, to let in everyone the provider signs in; it is empty");

        // The message gives the entry's place, not the entry, which may be a person's email address.
        foreach (var (index, entry) in (AllowedPeople ?? []).Index())
        {
            check.Require(
                !string.IsNullOrWhiteSpace(entry) && entry.Trim().Length == entry.Length,
                $"{nameof(AllowedPeople)}:{index}",
                "an email address or a sub, with no space around it");
        }
    }

    /// <summary>
    /// Applies the provider's options: the authorization code flow with PKCE, the response in the query, the session
    /// cookie as the sign-in scheme, and no saved tokens.
    /// </summary>
    /// <remarks>
    /// The response uses the query, not <c>form_post</c>, because the cross-site guard rejects a cross-site POST but allows
    /// a cross-site GET.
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
        if (AllowedPeople?.Any(IsEmail) is true)
        {
            options.Scope.Add(OpenIdConnectScope.Email);
        }

        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.RequireHttpsMetadata = !development;
        options.TokenValidationParameters.NameClaimType = ClaimTypes.Name;
        options.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
    }

    /// <summary>
    /// Wraps the service's own events with the package's. The provider's answer is counted against
    /// <paramref name="limit"/> before anything else, because the authentication handler answers the callback before the
    /// pipeline's rate limits run, and each answer costs a request to the provider. Before the service's <c>OnTokenValidated</c>, the principal is
    /// reduced as <see cref="KeepKeyAndName"/> describes, and a person <see cref="AllowedPeople"/> does not list is refused.
    /// After the service's <c>OnRemoteFailure</c>, a failed sign-in it did not handle is logged and the browser is redirected back to where it started, signed out, with the cookie of
    /// <see cref="SignInFailure"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The service set <c>EventsType</c>, which would replace these events.</exception>
    internal void ApplyEventsTo(OpenIdConnectOptions options, ISignInLimit limit, ILogger logger)
    {
        if (options.EventsType is not null)
        {
            throw new InvalidOperationException(
                "The OpenID Connect options set EventsType, which would replace the package's own events. "
                + "Set events on options.Events, not options.EventsType.");
        }

        Task<bool> AdmitAsync(HttpContext context, AuthenticationProperties? properties) =>
            limit.AdmitAsync(context, limited => SignInFailure.TrySendBack(limited, StartOf(limited.Request, properties, options)));

        var messageReceived = options.Events.OnMessageReceived;
        options.Events.OnMessageReceived = async context =>
        {
            context.HttpContext.Items[CountedKey] = true;
            if (!await AdmitAsync(context.HttpContext, context.Properties).ConfigureAwait(false))
            {
                context.HandleResponse();
                return;
            }

            await messageReceived(context).ConfigureAwait(false);
        };

        var tokenValidated = options.Events.OnTokenValidated;
        options.Events.OnTokenValidated = async context =>
        {
            KeepKeyAndName(context);
            if (!IsAnswered(context.Result))
            {
                RefuseUnlessAllowed(context, logger);
            }

            if (!IsAnswered(context.Result))
            {
                await tokenValidated(context).ConfigureAwait(false);
            }
        };

        var remoteFailure = options.Events.OnRemoteFailure;
        options.Events.OnRemoteFailure = async context =>
        {
            // The handler refuses some answers, such as one with no state, before it reports receiving them.
            if (!context.HttpContext.Items.ContainsKey(CountedKey)
                && !await AdmitAsync(context.HttpContext, context.Properties).ConfigureAwait(false))
            {
                context.HandleResponse();
                return;
            }

            await remoteFailure(context).ConfigureAwait(false);
            if (IsAnswered(context.Result))
            {
                return;
            }

            SignInLog.OpenIdSignInFailed(logger, context.Failure?.Message ?? "no reason given");
            SignInFailure.SendBack(context.HttpContext, StartOf(context.Request, context.Properties, options));
            context.HandleResponse();
        };
    }

    /// <summary>
    /// Wraps the session cookie's validation, so that a session ends once <see cref="AllowedPeople"/> no longer lists its
    /// person, before any other check of it.
    /// </summary>
    /// <remarks>An <c>IPersonCheck</c> would take the place of the service's own, since there can be only one.</remarks>
    internal void ApplyEventsTo(CookieAuthenticationOptions options, ILogger logger)
    {
        var validatePrincipal = options.Events.OnValidatePrincipal;
        options.Events.OnValidatePrincipal = async context =>
        {
            var subject = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!Allows(subject, context.Properties.Items.TryGetValue(AllowedEmailItem, out var email) ? email : null))
            {
                SignInLog.SessionRefused(logger, subject);
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name).ConfigureAwait(false);
                return;
            }

            await validatePrincipal(context).ConfigureAwait(false);
        };
    }

    /// <summary>Determines whether <see cref="AllowedPeople"/> is not set, or lists the person by either of what is known of them.</summary>
    internal bool Allows(string? subject, string? verifiedEmail) =>
        AllowedPeople is null
        || AllowedPeople.Any(entry => IsEmail(entry)
            ? string.Equals(entry, verifiedEmail, StringComparison.OrdinalIgnoreCase)
            : string.Equals(entry, subject, StringComparison.Ordinal));

    private static bool IsEmail(string entry) => entry.Contains('@', StringComparison.Ordinal);

    /// <summary>Gets the ID token's email address if the provider says it verified that it is the person's.</summary>
    private static string? VerifiedEmailOf(JwtSecurityToken token) =>
        bool.TryParse(token.Claims.FirstOrDefault(claim => claim.Type == JwtRegisteredClaimNames.EmailVerified)?.Value, out var isVerified) && isVerified
            ? token.Claims.FirstOrDefault(claim => claim.Type == JwtRegisteredClaimNames.Email)?.Value
            : null;

    /// <summary>
    /// Fails the sign-in of a person <see cref="AllowedPeople"/> does not list, or keeps the email address that let them in
    /// with the session.
    /// </summary>
    private void RefuseUnlessAllowed(TokenValidatedContext context, ILogger logger)
    {
        if (AllowedPeople is null)
        {
            return;
        }

        var subject = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = VerifiedEmailOf(context.SecurityToken);
        if (!Allows(subject, email))
        {
            SignInLog.SignInRefused(logger, subject);
            context.Fail($"The person is not in {SectionName}:{nameof(AllowedPeople)}.");
            return;
        }

        if (email is not null && Allows(subject: null, email))
        {
            context.Properties ??= new AuthenticationProperties();
            context.Properties.Items[AllowedEmailItem] = email;
        }
    }

    /// <summary>Gets the place a failed sign-in started from, or <see langword="null"/> if the callback does not say.</summary>
    /// <remarks>
    /// An event that fails the sign-in leaves the failure without its properties, so they are read again from the state,
    /// which only this service can have protected.
    /// </remarks>
    private static string? StartOf(HttpRequest request, AuthenticationProperties? properties, OpenIdConnectOptions options)
    {
        properties ??= options.StateDataFormat.Unprotect(request.Query[OpenIdConnectParameterNames.State]);
        return properties?.RedirectUri;
    }

    // ASP.NET declares an event's Result as non-nullable, but it is null until a handler answers the request or fails the
    // sign-in. The nullable parameter keeps the compiler and the IDE from reporting the check as unnecessary.
    private static bool IsAnswered(HandleRequestResult? result) => result is not null;

    /// <summary>
    /// Replaces the provider's claims with the person's key, their name, and the roles in the claim <see cref="RoleClaim"/>
    /// names, so that the session holds only what it uses.
    /// </summary>
    /// <remarks>A token with no <c>sub</c> fails, because the person would have no key.</remarks>
    internal void KeepKeyAndName(TokenValidatedContext context)
    {
        var principal = context.Principal;
        var subject = principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (principal is null || string.IsNullOrEmpty(subject))
        {
            context.Fail("The provider's ID token has no sub claim.");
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

    // Omits the secret and people's email addresses from anything that prints the settings, such as a log.
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(Authority)} = {Authority}, {nameof(ClientId)} = {ClientId}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(ClientSecret)} = {(ClientSecret is null ? "not set" : "set")}, {nameof(NameClaim)} = {NameClaim}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(FallbackNameClaim)} = {FallbackNameClaim}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(RoleClaim)} = {RoleClaim}, ");
        builder.Append(CultureInfo.InvariantCulture, $"{nameof(AllowedPeople)} = {(AllowedPeople is null ? "not set" : $"{AllowedPeople.Count} listed")}");
        return true;
    }
}
