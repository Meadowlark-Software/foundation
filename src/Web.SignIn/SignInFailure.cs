using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.SignIn;

// Static because it only answers the request it is given.

/// <summary>
/// Provides the answer to a sign-in through the provider that failed: a redirect back, signed out, with a cookie that tells
/// the client, which cannot learn of the failure otherwise.
/// </summary>
internal static class SignInFailure
{
    /// <summary>The cookie's name, which <c>Session.signInFailed</c> in <c>@meadowlark-software/angular</c> reads.</summary>
    public const string CookieName = "sign-in-failed";

    /// <summary>The time the client has to read the cookie, so a client that does not read it is not told of an old failure.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    /// <summary>Redirects the browser to <paramref name="place"/>, or to the root if that is not a place on this site, with the cookie.</summary>
    public static void SendBack(HttpContext context, string? place)
    {
        Mark(context);
        context.Response.Redirect(place is not null && OwnPlace.Is(place) ? place : "/");
    }

    /// <summary>
    /// Sends the browser back as <see cref="SendBack"/> does if it is opening a page, which would otherwise show the person
    /// the error's JSON. Returns <see langword="false"/> for any other request.
    /// </summary>
    public static bool TrySendBack(HttpContext context, string? place)
    {
        if (!string.Equals(context.Request.Headers["Sec-Fetch-Mode"], "navigate", StringComparison.Ordinal))
        {
            return false;
        }

        SendBack(context, place);
        return true;
    }

    /// <summary>Adds the cookie to the response. It says only that a sign-in failed; the reason is in the log.</summary>
    private static void Mark(HttpContext context) =>
        context.Response.Cookies.Append(CookieName, "1", new CookieOptions
        {
            // The client's script reads the cookie and deletes it.
            HttpOnly = false,
            IsEssential = true,
            MaxAge = Lifetime,
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps,
        });
}
