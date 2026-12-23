using System.Globalization;
using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>Represents the settings of how long a session lasts, bound from the <c>SignIn</c> configuration section.</summary>
/// <remarks>
/// Using a session renews it, but never past its maximum age. An idle timeout that is not positive, or is longer than the
/// maximum age, stops the app from starting.
/// </remarks>
public sealed record SignInSettings : ICheckedSettings
{
    internal const string SectionName = "SignIn";

    /// <summary>The session cookie's name; the <c>__Host-</c> prefix restricts it to this host, HTTPS, and every path.</summary>
    internal const string CookieName = "__Host-session";

    /// <summary>The session property that holds the sign-in time, which renewal does not change.</summary>
    internal const string SignedInAtItem = "signed-in-at";

    /// <summary>The sign-out property that marks a session replaced by a sign-in on the same request.</summary>
    private const string ReplacedItem = "replaced";

    /// <summary>Gets how long a session lasts unused. The default is one hour.</summary>
    /// <remarks>Each use after half the timeout renews the session.</remarks>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Gets how long after sign-in a session ends, however much it is used. The default is 12 hours.</summary>
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(12);

    /// <summary>
    /// Gets a value indicating whether the browser keeps the session's cookie after it closes. The default is
    /// <see langword="false"/>, which ends the session with the browser.
    /// </summary>
    /// <remarks>
    /// The cookie then lasts until the session does, by <see cref="IdleTimeout"/> and <see cref="MaxAge"/>, so on a shared
    /// computer the next person finds the session open unless its owner signed out. A change applies from the next sign-in.
    /// </remarks>
    public bool IsPersistent { get; init; }

    void ICheckedSettings.Check(SettingsCheck check) => check
        .Require(IdleTimeout > TimeSpan.Zero, nameof(IdleTimeout), $"above zero; it is {IdleTimeout}")
        .Require(MaxAge >= IdleTimeout, nameof(MaxAge), $"no shorter than {SectionName}:{nameof(IdleTimeout)}, {IdleTimeout}; it is {MaxAge}");

    internal void ApplyTo(CookieAuthenticationOptions options, TimeProvider time)
    {
        options.TimeProvider = time;
        options.Cookie.Name = CookieName;
        options.Cookie.Path = "/";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.IsEssential = true;
        options.ExpireTimeSpan = IdleTimeout;
        options.SlidingExpiration = true;
    }

    /// <summary>
    /// Wraps the service's cookie events with the package's, in whichever order they were configured.
    /// </summary>
    /// <exception cref="InvalidOperationException">The service set <c>EventsType</c>, which would skip the age limit.</exception>
    /// <remarks>
    /// A service's <c>OnValidatePrincipal</c> runs only for a session within its age limit whose person has not signed out
    /// since, and its <c>OnSigningIn</c> after the sign-in time is recorded. Signing out ends every earlier session of the
    /// person through the app's <see cref="IPersonSignOuts"/>. Signing in ends the request's existing
    /// session. The redirects answer 401 and 403, since an API has no page to redirect to.
    /// </remarks>
    internal void ApplyEventsTo(CookieAuthenticationOptions options, TimeProvider time)
    {
        if (options.EventsType is not null)
        {
            throw new InvalidOperationException(
                "The session cookie's options.EventsType is set, which would skip the session's age limit. Set the events on options.Events, not options.EventsType.");
        }

        // An API answers with a status for the client to act on, never a redirect to a sign-in page it does not have.
        // ASP.NET already does this for endpoints that answer JSON; these cover the rest, such as a file download.
        options.Events.OnRedirectToLogin = context => Answer(context.Response, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Answer(context.Response, StatusCodes.Status403Forbidden);

        var signingIn = options.Events.OnSigningIn;
        options.Events.OnSigningIn = async context =>
        {
            context.Properties.Items.TryAdd(SignedInAtItem, time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            // Never set to false, so that a service's own sign-in can still ask for one session to be kept.
            if (IsPersistent)
            {
                context.Properties.IsPersistent = true;
            }

            await EndReplacedAsync(context).ConfigureAwait(false);
            await signingIn(context).ConfigureAwait(false);
        };

        var validatePrincipal = options.Events.OnValidatePrincipal;
        options.Events.OnValidatePrincipal = async context =>
        {
            if (await EndIfTooOldAsync(context, time).ConfigureAwait(false)
                || await EndIfSignedOutSinceAsync(context).ConfigureAwait(false)
                || await EndIfRefusedAsync(context).ConfigureAwait(false))
            {
                return;
            }

            await validatePrincipal(context).ConfigureAwait(false);
        };

        // This uses the request's person, not the session being signed out. A session refused during validation has no
        // person yet, so refusing it records nothing, and the person's later sign-in stays valid. A sign-in that replaces
        // a session records nothing either, because the session's owner did not ask to sign out of their other browsers.
        var signingOut = options.Events.OnSigningOut;
        options.Events.OnSigningOut = async context =>
        {
            if (!context.Properties.Items.ContainsKey(ReplacedItem))
            {
                var http = context.HttpContext;
                await http.RequestServices.GetRequiredService<SessionSignOuts>()
                    .SignOutAsync(http.User, http.RequestAborted)
                    .ConfigureAwait(false);
            }

            await signingOut(context).ConfigureAwait(false);
        };
    }

    private static DateTimeOffset? SignedInAt(AuthenticationProperties properties) =>
        properties.Items.TryGetValue(SignedInAtItem, out var text)
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
            ? at
            : null;

    private static async Task EndAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the request's existing session when sessions are kept in a store, so the new sign-in gets a new key.
    /// </summary>
    /// <remarks>
    /// Otherwise the cookie handler reuses the key, so a copy of the old cookie would open the new session. A session kept
    /// entirely in the cookie has no key to reuse.
    /// </remarks>
    private static async Task EndReplacedAsync(CookieSigningInContext context)
    {
        if (context.Options.SessionStore is not null
            && context.Options.Cookie.Name is { } cookie
            && context.Request.Cookies.ContainsKey(cookie))
        {
            var replaced = new AuthenticationProperties();
            replaced.Items[ReplacedItem] = bool.TrueString;
            await context.HttpContext.SignOutAsync(context.Scheme.Name, replaced).ConfigureAwait(false);
        }
    }

    /// <summary>Ends the session if its person signed out since it signed in, and returns whether it did.</summary>
    private static async Task<bool> EndIfSignedOutSinceAsync(CookieValidatePrincipalContext context)
    {
        if (context.Principal?.PersonKey() is not { } person || SignedInAt(context.Properties) is not { } signedInAt)
        {
            return false;
        }

        var signOuts = context.HttpContext.RequestServices.GetRequiredService<SessionSignOuts>();
        if (!await signOuts.SignedOutSinceAsync(person, signedInAt, context.HttpContext.RequestAborted).ConfigureAwait(false))
        {
            return false;
        }

        await EndAsync(context).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Ends the session if the app's <see cref="IPersonCheck"/> refuses its person, for an endpoint that needs one, and
    /// returns whether it did.
    /// </summary>
    /// <remarks>An exception from the check propagates, so the request is answered 503.</remarks>
    private static async Task<bool> EndIfRefusedAsync(CookieValidatePrincipalContext context)
    {
        var http = context.HttpContext;
        if (context.Principal is not { } person
            || http.RequestServices.GetService<IPersonCheck>() is not { } check
            || http.GetEndpoint() is not { } endpoint
            || endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || await check.MayKeepSessionAsync(person, http.RequestAborted).ConfigureAwait(false))
        {
            return false;
        }

        await EndAsync(context).ConfigureAwait(false);
        return true;
    }

    private static Task Answer(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }

    /// <summary>Ends the session if it is past its age limit, and returns whether it did.</summary>
    private async Task<bool> EndIfTooOldAsync(CookieValidatePrincipalContext context, TimeProvider time)
    {
        var signedInAt = SignedInAt(context.Properties);
        if (signedInAt is null || time.GetUtcNow() - signedInAt.Value >= MaxAge)
        {
            await EndAsync(context).ConfigureAwait(false);
            return true;
        }

        return false;
    }
}
