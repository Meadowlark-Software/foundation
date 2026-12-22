using Microsoft.AspNetCore.Http;

namespace Meadowlark.Foundation.Web.SignIn;

// Static because it holds only the shape of one cookie.

/// <summary>
/// Provides the cookie that tells the client a sign-in through the provider failed, which it cannot learn otherwise: the
/// browser comes back by a redirect, signed out, as if it had never left.
/// </summary>
internal static class SignInFailure
{
    /// <summary>The cookie's name, which <c>Session.signInFailed</c> in <c>@meadowlark-software/angular</c> reads.</summary>
    public const string CookieName = "sign-in-failed";

    /// <summary>The time the client has to read the cookie, so a client that does not read it is not told of an old failure.</summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    /// <summary>Adds the cookie to the response. It says only that a sign-in failed; the reason is in the log.</summary>
    public static void Mark(HttpContext context) =>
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
