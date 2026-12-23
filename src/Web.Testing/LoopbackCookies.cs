using System.Globalization;

namespace Meadowlark.Foundation.Web.Testing;

/// <summary>
/// Represents an HTTP message handler that keeps the cookies a site sets and sends them back, as a browser does on
/// <c>localhost</c>, and follows no redirects.
/// </summary>
/// <remarks>
/// <para>
/// Browsers treat <c>localhost</c> as secure, so they send a Secure cookie, such as the session's, over plain HTTP. .NET's
/// cookie container does not. Use this handler as
/// <c>new HttpClient(new LoopbackCookies()) { BaseAddress = site.Address }</c>, or through a site's
/// <c>ClientKeepingCookies</c>.
/// </para>
/// <para>
/// The handler keeps and sends cookies only for a loopback address, such as <c>127.0.0.1</c> or <c>localhost</c>. It keeps
/// one site's cookies by name, ignoring their domain, path, and expiry, except that it removes a cookie the site clears
/// with an empty value, a <c>Max-Age</c> of 0 or less, or a past <c>Expires</c>. Use one instance for each person.
/// </para>
/// </remarks>
public sealed class LoopbackCookies : DelegatingHandler
{
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;

    /// <summary>Initializes a new instance of the <see cref="LoopbackCookies"/> class that sends requests itself.</summary>
    /// <param name="time">
    /// The clock that determines whether an <c>Expires</c> is past, or <see langword="null"/> for <see cref="TimeProvider.System"/>.
    /// </param>
    public LoopbackCookies(TimeProvider? time = null)
        : this(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false }, time ?? TimeProvider.System)
    {
    }

    /// <summary>Initializes a new instance that sends requests through <paramref name="inner"/>, for a test that inspects them.</summary>
    internal LoopbackCookies(HttpMessageHandler inner, TimeProvider time)
        : base(inner)
    {
        _time = time;
    }

    /// <summary>Gets the value of the kept cookie with the specified name.</summary>
    /// <param name="name">The name of the cookie.</param>
    /// <returns>The cookie's value, or <see langword="null"/> if no cookie with that name is kept.</returns>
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

    /// <summary>Sends the request with the kept cookies, then keeps or removes the cookies the response sets.</summary>
    /// <param name="request">The request to send.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the response.</returns>
    /// <exception cref="InvalidOperationException">The site set a cookie with no name.</exception>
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
            throw new InvalidOperationException($"The site set a cookie with no name: '{setCookie}'.");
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
