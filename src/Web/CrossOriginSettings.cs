using Meadowlark.Foundation.Hosting;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// Represents the other sites whose pages may read the responses of endpoints that use <c>AllowCrossOrigin</c>, bound
/// from the <c>Cors</c> configuration section.
/// </summary>
/// <remarks>Only GET and HEAD are allowed, never with credentials.</remarks>
public sealed record CrossOriginSettings : ICheckedSettings
{
    internal const string SectionName = "Cors";

    internal const string PolicyName = "Meadowlark.Foundation.Web.CrossOrigin";

    /// <summary>
    /// Gets the allowed origins, such as <c>https://tools.example.com</c>, each as a browser sends it. The default is empty,
    /// so no other site may read any response.
    /// </summary>
    /// <remarks>
    /// An origin that is not a plain <c>https://host[:port]</c> or <c>http://host[:port]</c>, such as one with a path, a
    /// trailing slash, or a wildcard, stops the app from starting.
    /// </remarks>
    public IReadOnlyList<string> AllowedOrigins { get; init; } = [];

    void ICheckedSettings.Check(SettingsCheck check)
    {
        for (var index = 0; index < AllowedOrigins.Count; index++)
        {
            var origin = AllowedOrigins[index];
            check.Require(
                IsOrigin(origin),
                $"{nameof(AllowedOrigins)}:{index}",
                $"an origin as a browser sends it, https://host or https://host:port, with no path, trailing slash or wildcard; it is \"{origin}\"");
        }
    }

    internal void ApplyTo(CorsOptions options) =>
        options.AddPolicy(PolicyName, policy => policy
            .WithOrigins([.. AllowedOrigins])
            .WithMethods(HttpMethods.Get, HttpMethods.Head)
            .WithExposedHeaders("Retry-After"));

    /// <summary>
    /// Gets the output cache key: the request's origin when it is allowed, otherwise empty, so one origin's CORS headers
    /// are never replayed to another and an unlisted origin cannot fill the cache.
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
