using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web;

/// <summary>Represents the settings that <c>AddWebDefaults</c> reads, with one property for each configuration section.</summary>
/// <remarks>
/// Each section is bound from configuration first, so a value set in code, such as
/// <c>builder.AddWebDefaults(web =&gt; web with { Hsts = web.Hsts with { IncludeSubDomains = true } })</c>, overrides
/// configuration, and a value not set in code keeps the configured one. The result is validated as configuration is.
/// </remarks>
public sealed record WebDefaults
{
    /// <summary>Gets the trusted proxies, from the <c>ForwardedHeaders</c> section.</summary>
    public required ForwardedHeadersSettings ForwardedHeaders { get; init; }

    /// <summary>Gets the HSTS settings, from the <c>Hsts</c> section.</summary>
    public required HstsSettings Hsts { get; init; }

    /// <summary>Gets the cross-origin settings for endpoints that use <c>AllowCrossOrigin</c>, from the <c>Cors</c> section.</summary>
    public CrossOriginSettings CrossOrigin { get; init; } = new();

    /// <summary>Gets the output cache settings for endpoints that use <c>CacheAnswers</c>, from the <c>OutputCache</c> section.</summary>
    public AnswerCacheSettings OutputCache { get; init; } = new();

    /// <summary>Gets the rate limits, from the <c>RateLimits</c> section.</summary>
    public required RateLimitSettings RateLimits { get; init; }

    /// <summary>
    /// Gets a callback that configures the service's own rate limits after the package's. The default is
    /// <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// A value the callback sets takes precedence, such as its own <see cref="RateLimiterOptions.GlobalLimiter"/> in place of
    /// <see cref="RateLimits"/>, or its own <see cref="RateLimiterOptions.OnRejected"/>. <see cref="Web.RateLimits.SignIn"/>,
    /// <see cref="Web.RateLimits.Costly"/>, and the limit on the client's files remain. When set, the <c>RateLimits</c>
    /// section may hold the service's own settings, which <see cref="OwnRateLimitSettings"/> names.
    /// </remarks>
    public Action<RateLimiterOptions>? OwnRateLimits { get; init; }

    /// <summary>
    /// Gets the type to which the service binds its own settings in the <c>RateLimits</c> section, such as
    /// <c>typeof(MyRateLimits)</c>. The default is <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// When set, a key that neither this type nor <see cref="RateLimitSettings"/> has stops the app from starting. When
    /// <see langword="null"/> and <see cref="OwnRateLimits"/> is set, the section is not validated.
    /// </remarks>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
    public Type? OwnRateLimitSettings { get; init; }

    /// <summary>
    /// Gets the maximum request body size Kestrel reads, in bytes, from <c>Kestrel:Limits:MaxRequestBodySize</c>. The
    /// default is <see cref="DefaultMaxRequestBodyBytes"/>.
    /// </summary>
    /// <remarks>
    /// It is never unlimited, and a larger body is answered 413. An endpoint that accepts more, such as an upload, uses
    /// <c>[RequestSizeLimit]</c> or <c>.WithMetadata(new RequestSizeLimitAttribute(bytes))</c>. This is Kestrel's limit
    /// only, not IIS's or HTTP.sys's. It overrides a <c>ConfigureKestrel</c> registered before <c>AddWebDefaults</c>, so set it
    /// here or by the key.
    /// </remarks>
    public long MaxRequestBodyBytes { get; init; } = DefaultMaxRequestBodyBytes;

    /// <summary>The default maximum request body size: one megabyte.</summary>
    public static readonly long DefaultMaxRequestBodyBytes = 1024 * 1024;

    /// <summary>
    /// Gets the exception types, besides <see cref="ServiceUnavailableException"/>, that mean a dependency did not respond,
    /// such as <c>typeof(TimeoutException)</c>. The default is empty.
    /// </summary>
    /// <remarks>
    /// An uncaught exception of one of these types, or a derived type, is answered 503 as a problem whose code is
    /// <see cref="ServiceUnavailableException.ProblemCode"/>, with no <c>Retry-After</c>.
    /// </remarks>
    public IReadOnlyList<Type> ServiceUnavailableExceptions { get; init; } = [];

    /// <summary>
    /// Gets the naming policy for enum names in the API's JSON and document, such as
    /// <see cref="JsonNamingPolicy.CamelCase"/> for <c>"pending"</c>. Enums are written and read by name with no
    /// <c>[JsonConverter]</c>. The default is <see langword="null"/>, which keeps the C# names, such as
    /// <c>"Pending"</c>.
    /// </summary>
    public JsonNamingPolicy? EnumNaming { get; init; }

    /// <summary>
    /// Gets the content types of the client's files that are compressed. The default is
    /// <see cref="DefaultCompressedFileTypes"/>.
    /// </summary>
    /// <remarks>
    /// To add JSON files, such as a search index, use
    /// <c>web =&gt; web with { CompressedFileTypes = [.. web.CompressedFileTypes, "application/json"] }</c>. API responses
    /// are controlled by <c>WebPipeline.CompressApi</c> instead.
    /// </remarks>
    public IReadOnlyList<string> CompressedFileTypes { get; init; } = DefaultCompressedFileTypes;

    /// <summary>The default content types of the client's files that are compressed: HTML, CSS, JavaScript, and SVG.</summary>
    public static readonly IReadOnlyList<string> DefaultCompressedFileTypes = ClientPages.CompressedTypes;
}
