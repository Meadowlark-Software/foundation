using System.Globalization;
using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// How long a session lasts, bound from the <c>SignIn</c> section: renewed by use until it has been idle too long, and
/// never past its age limit. An idle timeout not above zero, or longer than the age limit, stops the start.
/// </summary>
public sealed record SignInSettings : ICheckedSettings
{
    internal const string SectionName = "SignIn";

    /// <summary>The session cookie's name: <c>__Host-</c> makes the browser keep it to this host, over HTTPS, for every path.</summary>
    internal const string CookieName = "__Host-session";

    /// <summary>The item of a session that holds when its person signed in, which renewing it does not move.</summary>
    internal const string SignedInAtItem = "signed-in-at";

    /// <summary>The item of a sign-out that ends a session because a sign-in on the same request replaces it.</summary>
    private const string ReplacedItem = "replaced";

    /// <summary>How long a session lasts unused, an hour unless set; each use past halfway renews it.</summary>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromHours(1);

    /// <summary>How long after signing in a session ends, however much it is used; twelve hours unless set.</summary>
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(12);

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
    /// Sets the events the package needs, around any a service set itself, whichever it configured first: a service's
    /// <c>OnValidatePrincipal</c> runs only for a session still within its age limit, and its <c>OnSigningIn</c> after the
    /// time of signing in is recorded, and runs only for a session whose person has not signed out since. Signing out
    /// records the time for the person, so every session of theirs signed in before it is refused, on every instance that
    /// shares the cache. Signing in ends the session the request already carries. The redirects stay the package's, since an API has no page to send anyone to.
    /// </summary>
    /// <exception cref="InvalidOperationException">The service set <c>EventsType</c>, which would skip the age limit.</exception>
    internal void ApplyEventsTo(CookieAuthenticationOptions options, TimeProvider time)
    {
        if (options.EventsType is not null)
        {
            throw new InvalidOperationException(
                "Set the session cookie's events on options.Events, not options.EventsType, which would skip the session's age limit.");
        }

        // An API answers with a status for the client to act on, never a redirect to a sign-in page it does not have.
        // ASP.NET already does for endpoints that answer JSON; these cover the rest, such as a file download.
        options.Events.OnRedirectToLogin = context => Answer(context.Response, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Answer(context.Response, StatusCodes.Status403Forbidden);

        var signingIn = options.Events.OnSigningIn;
        options.Events.OnSigningIn = async context =>
        {
            context.Properties.Items.TryAdd(SignedInAtItem, time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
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

        // The request's person, not the session being signed out: a session refused on its way in has no person yet, so
        // refusing it records nothing, and a later sign-in of theirs still stands. Nor does a sign-in that replaces the
        // session: whoever it belonged to did not ask to leave their other browsers.
        var signingOut = options.Events.OnSigningOut;
        options.Events.OnSigningOut = async context =>
        {
            if (!context.Properties.Items.ContainsKey(ReplacedItem))
            {
                var http = context.HttpContext;
                await http.RequestServices.GetRequiredService<DistributedCacheSignOuts>()
                    .RecordSigningOutAsync(http.User, http.RequestAborted)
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
    /// Ends the session the request carries, if the app keeps sessions in a store, so the sign-in under way gets a new key.
    /// </summary>
    /// <remarks>
    /// The cookie handler otherwise gives that session to whoever signs in, under the same key, so a copy of the cookie
    /// someone took beforehand would open the new person's session. It stores the new session after this event, and by
    /// then has forgotten the key this ended. A session kept whole in the cookie has no key to carry over.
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

    /// <summary>Ends the session if its person signed out since it signed in, and says whether it did.</summary>
    private static async Task<bool> EndIfSignedOutSinceAsync(CookieValidatePrincipalContext context)
    {
        if (context.Principal?.PersonKey() is not { } person || SignedInAt(context.Properties) is not { } signedInAt)
        {
            return false;
        }

        var signOuts = context.HttpContext.RequestServices.GetRequiredService<DistributedCacheSignOuts>();
        if (!await signOuts.SignedOutSinceAsync(person, signedInAt, context.HttpContext.RequestAborted).ConfigureAwait(false))
        {
            return false;
        }

        await EndAsync(context).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Ends the session if the app's <see cref="IPersonCheck"/> refuses its person, for an endpoint that needs one, and
    /// says whether it did. An exception from the check goes on, for the request to be answered 503.
    /// </summary>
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

    /// <summary>Ends the session if it is past its age limit, and says whether it did.</summary>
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
