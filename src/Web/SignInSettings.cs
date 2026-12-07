using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// How long a session lasts, bound from the <c>SignIn</c> section: renewed by use until it has been idle too long, and
/// never past its age limit. An idle timeout not above zero, or longer than the age limit, stops the start.
/// </summary>
public sealed record SignInSettings
{
    internal const string SectionName = "SignIn";

    /// <summary>The session cookie's name: <c>__Host-</c> makes the browser keep it to this host, over HTTPS, for every path.</summary>
    internal const string CookieName = "__Host-session";

    /// <summary>The item of a session that holds when its person signed in, which renewing it does not move.</summary>
    internal const string SignedInAtItem = "signed-in-at";

    /// <summary>How long a session lasts unused, an hour unless set; each use past halfway renews it.</summary>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromHours(1);

    /// <summary>How long after signing in a session ends, however much it is used; twelve hours unless set.</summary>
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(12);

    internal void ThrowIfInvalid()
    {
        if (IdleTimeout <= TimeSpan.Zero || MaxAge < IdleTimeout)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(IdleTimeout)} must be above zero and no longer than {SectionName}:{nameof(MaxAge)}; they are {IdleTimeout} and {MaxAge}.");
        }
    }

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
    /// time of signing in is recorded. The redirects stay the package's, since an API has no page to send anyone to.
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
        options.Events.OnSigningIn = context =>
        {
            context.Properties.Items.TryAdd(SignedInAtItem, time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            return signingIn(context);
        };

        var validatePrincipal = options.Events.OnValidatePrincipal;
        options.Events.OnValidatePrincipal = async context =>
        {
            if (await EndIfTooOldAsync(context, time).ConfigureAwait(false))
            {
                return;
            }

            await validatePrincipal(context).ConfigureAwait(false);
        };
    }

    private static Task Answer(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }

    /// <summary>Ends the session if it is past its age limit, and says whether it did.</summary>
    private async Task<bool> EndIfTooOldAsync(CookieValidatePrincipalContext context, TimeProvider time)
    {
        var signedInAt = context.Properties.Items.TryGetValue(SignedInAtItem, out var text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                ? at
                : (DateTimeOffset?)null;
        if (signedInAt is null || time.GetUtcNow() - signedInAt.Value >= MaxAge)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
            return true;
        }

        return false;
    }
}
