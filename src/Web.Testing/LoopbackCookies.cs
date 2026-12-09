using System.Globalization;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Keeps the cookies a site sets and sends them back, as a browser does on <c>localhost</c>, which it counts as secure: so
/// a Secure cookie, as the session's always is, comes back over a test's plain HTTP to a loopback address, which .NET's own
/// cookie container refuses. It follows no redirects, so a test sees each as it is answered:
/// <c>new HttpClient(new LoopbackCookies()) { BaseAddress = site.Address }</c>, or a site's <c>ClientKeepingCookies</c>.
/// </summary>
/// <remarks>
/// It keeps and sends cookies only for a loopback address, such as <c>127.0.0.1</c> or <c>localhost</c>, so a cookie never
/// leaves the machine; a request elsewhere goes without them, and what its answer sets is not kept. It keeps one site's
/// cookies by name, ignoring their domain, path and expiry but for a cookie the site clears, with an empty value, a
/// <c>Max-Age</c> of 0 or less, or an <c>Expires</c> already past, which it forgets. A client keeps one person's cookies;
/// a test of two people uses two.
/// </remarks>
public sealed class LoopbackCookies : DelegatingHandler
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;

    /// <summary>
    /// Sends requests itself, with no cookies but those it keeps, and follows no redirects; <paramref name="time"/>, the
    /// system's clock unless given, says whether an <c>Expires</c> is past.
    /// </summary>
    public LoopbackCookies(TimeProvider? time = null)
        : this(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false }, time ?? TimeProvider.System)
    {
    }

    /// <summary>Sends requests through <paramref name="inner"/>, so a test sees what would go out without sending it.</summary>
    internal LoopbackCookies(HttpMessageHandler inner, TimeProvider time)
        : base(inner)
    {
        _time = time;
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
        var loopback = request.RequestUri is { IsAbsoluteUri: true, IsLoopback: true };
        lock (_cookies)
        {
            if (loopback && _cookies.Count > 0)
            {
                request.Headers.Add("Cookie", string.Join("; ", _cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
            }
        }

        var response = await base.SendAsync(request, cancellationToken);
        if (loopback && response.Headers.TryGetValues("Set-Cookie", out var setCookies))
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
            || parts.Any(part => part.StartsWith("expires=", StringComparison.OrdinalIgnoreCase)
                && DateTimeOffset.TryParse(part["expires=".Length..], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expires)
                && expires <= _time.GetUtcNow())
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
