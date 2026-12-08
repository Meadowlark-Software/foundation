using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The other sites whose pages may read the answers of the endpoints that <c>AllowCrossOrigin</c>, bound from the
/// <c>Cors</c> section. Only GET and HEAD, never with the person's cookies, as no other site acts for anyone signed in
/// here; an origin that is not a plain <c>https://host[:port]</c> or <c>http://host[:port]</c> stops the start.
/// </summary>
public sealed record CrossOriginSettings
{
    internal const string SectionName = "Cors";

    internal const string PolicyName = "Meadowlark.Foundation.Web.CrossOrigin";

    /// <summary>
    /// The origins, such as <c>https://tools.example.com</c>, each as a browser sends it: a scheme and a host, a port if
    /// it is not the scheme's own, and no path or trailing slash. None unless set, so no other site may read any answer.
    /// </summary>
    public IReadOnlyList<string> AllowedOrigins { get; init; } = [];

    internal void ThrowIfInvalid()
    {
        string[] invalid = [.. AllowedOrigins.Where(origin => !IsOrigin(origin))];
        if (invalid.Length > 0)
        {
            throw new InvalidOperationException(
                $"{SectionName}:{nameof(AllowedOrigins)} holds {string.Join(", ", invalid.Select(origin => $"\"{origin}\""))}, " +
                "which a browser never sends as an origin: give each as https://host or https://host:port, with no path, " +
                "trailing slash or wildcard.");
        }
    }

    internal void ApplyTo(CorsOptions options) =>
        options.AddPolicy(PolicyName, policy => policy
            .WithOrigins([.. AllowedOrigins])
            .WithMethods(HttpMethods.Get, HttpMethods.Head)
            .WithExposedHeaders("Retry-After"));

    /// <summary>
    /// What a cached answer varies by: the request's origin when it is allowed, whose CORS headers the answer carries,
    /// and nothing otherwise, so one origin's headers are never replayed to another, and an unlisted origin cannot fill
    /// the cache with copies.
    /// </summary>
    internal static KeyValuePair<string, string> CacheKey(HttpContext context)
    {
        var origin = context.Request.Headers.Origin.ToString();
        var allowed = context.RequestServices.GetService<CrossOriginSettings>()?.AllowedOrigins
            .Any(listed => string.Equals(listed, origin, StringComparison.OrdinalIgnoreCase)) is true;
        return new("origin", allowed ? origin.ToLowerInvariant() : "");
    }

    private static bool IsOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase)
        && !origin.Contains('*', StringComparison.Ordinal);
}
