using System.Globalization;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Keeps the cookies a site sets and sends them back, as a browser does on <c>localhost</c>, which it counts as secure: so
/// a Secure cookie, as the session's always is, comes back over a test's plain HTTP to a loopback address, which .NET's own
/// cookie container refuses. It follows no redirects, so a test sees each as it is answered:
/// <c>new HttpClient(new LoopbackCookies()) { BaseAddress = site.Address }</c>, or a site's <c>ClientKeepingCookies</c>.
/// </summary>
/// <remarks>
/// It keeps one site's cookies by name, ignoring their domain, path and expiry but for a cookie the site clears, with an
/// empty value, a <c>Max-Age</c> of 0 or less, or an <c>Expires</c> in 1970, which it forgets. A client keeps one person's
/// cookies; a test of two people uses two.
/// </remarks>
public sealed class LoopbackCookies : DelegatingHandler
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    /// <summary>Sends requests itself, with no cookies but those it keeps, and follows no redirects.</summary>
    public LoopbackCookies()
        : base(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
    {
    }

    /// <summary>The value of the cookie kept by that name, or null.</summary>
    public string? this[string name]
    {
        get
        {
            lock (_cookies)
            {
                return _cookies.GetValueOrDefault(name);
            }
        }
    }

    /// <summary>Sends the kept cookies with the request, and keeps or forgets those the answer sets.</summary>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (_cookies)
        {
            if (_cookies.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
            }
        }

        var response = await base.SendAsync(request, cancellationToken);
        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            lock (_cookies)
            {
                foreach (var setCookie in setCookies)
                {
                    Keep(setCookie);
                }
            }
        }

        return response;
    }

    private void Keep(string setCookie)
    {
        var parts = setCookie.Split(';', StringSplitOptions.TrimEntries);
        var separator = parts[0].IndexOf('=', StringComparison.Ordinal);
        if (separator <= 0)
        {
            throw new InvalidOperationException($"The site set a cookie with no name: \"{setCookie}\".");
        }

        var name = parts[0][..separator];
        var value = parts[0][(separator + 1)..];
        var cleared = value.Length == 0
            || parts.Any(part => part.StartsWith("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase))
            || parts.Any(part => part.StartsWith("max-age=", StringComparison.OrdinalIgnoreCase)
                && long.TryParse(part["max-age=".Length..], CultureInfo.InvariantCulture, out var seconds)
                && seconds <= 0);
        if (cleared)
        {
            _cookies.Remove(name);
        }
        else
        {
            _cookies[name] = value;
        }
    }
}
