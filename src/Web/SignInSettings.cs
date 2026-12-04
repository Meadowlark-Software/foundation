using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web;

/// <summary>How long a session lasts: renewed by use until it has been idle too long, and never past its age limit.</summary>
internal sealed record SignInSettings
{
    public const string SectionName = "SignIn";

    /// <summary>The session cookie's name: <c>__Host-</c> makes the browser keep it to this host, over HTTPS, for every path.</summary>
    public const string CookieName = "__Host-session";

    /// <summary>The item of a session that holds when its person signed in, which renewing it does not move.</summary>
    public const string SignedInAtItem = "signed-in-at";

    /// <summary>How long a session lasts unused; each use past halfway renews it.</summary>
    public TimeSpan IdleTimeout { get; init; } = TimeSpan.FromHours(1);

    /// <summary>How long after signing in a session ends, however much it is used.</summary>
    public TimeSpan MaxAge { get; init; } = TimeSpan.FromHours(12);

    public void ThrowIfInvalid()
    {
        if (IdleTimeout <= TimeSpan.Zero || MaxAge < IdleTimeout)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(IdleTimeout)} must be above zero and no longer than {SectionName}:{nameof(MaxAge)}; they are {IdleTimeout} and {MaxAge}.");
        }
    }

    public void ApplyTo(CookieAuthenticationOptions options, TimeProvider time)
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

        // An API answers with a status for the client to act on, never a redirect to a sign-in page it does not have.
        // ASP.NET already does for endpoints that answer JSON; these cover the rest, such as a file download.
        options.Events.OnRedirectToLogin = context => Answer(context.Response, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Answer(context.Response, StatusCodes.Status403Forbidden);
        options.Events.OnSigningIn = context =>
        {
            context.Properties.Items.TryAdd(SignedInAtItem, time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture));
            return Task.CompletedTask;
        };
        options.Events.OnValidatePrincipal = context => EndIfTooOldAsync(context, time);
    }

    private static Task Answer(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }

    private async Task EndIfTooOldAsync(CookieValidatePrincipalContext context, TimeProvider time)
    {
        var signedInAt = context.Properties.Items.TryGetValue(SignedInAtItem, out var text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)
                ? at
                : (DateTimeOffset?)null;
        if (signedInAt is null || time.GetUtcNow() - signedInAt.Value >= MaxAge)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        }
    }
}
