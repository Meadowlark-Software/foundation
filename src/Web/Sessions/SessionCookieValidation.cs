using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Web.Sessions;

/// <summary>
/// Refuses session cookie options that a service changed so the cookie lost what its <c>__Host-</c> name promises: kept
/// to this host, for every path, over HTTPS, from the site's own pages, and away from scripts.
/// </summary>
/// <remarks>
/// Options validation runs after every <c>Configure</c> and <c>PostConfigure</c>, whatever order they were registered
/// in, so it sees what the cookie will be. A browser drops a <c>__Host-</c> cookie with a domain, another path or no
/// Secure, so without this a changed cookie would end every session at once rather than stop the start.
/// </remarks>
internal sealed class SessionCookieValidation : IValidateOptions<CookieAuthenticationOptions>
{
    public ValidateOptionsResult Validate(string? name, CookieAuthenticationOptions options)
    {
        if (name != CookieAuthenticationDefaults.AuthenticationScheme)
        {
            return ValidateOptionsResult.Skip;
        }

        var cookie = options.Cookie;
        var changed = new List<string>();
        Expect(changed, "Cookie.Name", cookie.Name, SignInSettings.CookieName);
        Expect(changed, "Cookie.Path", cookie.Path, "/");
        Expect(changed, "Cookie.Domain", cookie.Domain, null);
        Expect(changed, "Cookie.SecurePolicy", cookie.SecurePolicy, CookieSecurePolicy.Always);
        Expect(changed, "Cookie.HttpOnly", cookie.HttpOnly, true);
        Expect(changed, "Cookie.SameSite", cookie.SameSite, SameSiteMode.Strict);
        return changed.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"The session cookie's options were changed: {string.Join("; ", changed)}. They keep the cookie to this host, "
                + "over HTTPS, from the site's own pages and away from scripts, so AddCookieSignIn's configure may set its "
                + "events but not these.");
    }

    private static void Expect<T>(List<string> changed, string option, T actual, T expected)
    {
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
        {
            changed.Add(string.Create(CultureInfo.InvariantCulture, $"{option} is {Show(actual)}, expected {Show(expected)}"));
        }
    }

    private static string Show<T>(T value) => value is null ? "not set" : string.Create(CultureInfo.InvariantCulture, $"'{value}'");
}
