using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.AspNetCore.RateLimiting;

namespace Meadowlark.Foundation.Web;

/// <summary>
/// The settings <c>AddWebDefaults</c> reads, one property for each configuration section, for a composition root to
/// change in code: <c>builder.AddWebDefaults(web =&gt; web with { Hsts = web.Hsts with { IncludeSubDomains = true } })</c>.
/// </summary>
/// <remarks>
/// Each section is bound from configuration first, so a value set in code wins over the same value in configuration,
/// and one not set in code keeps what configuration says. The result is checked as a whole, as configuration alone is.
/// </remarks>
public sealed record WebDefaults
{
    /// <summary>The proxies whose word is taken for how a request reached them: the <c>ForwardedHeaders</c> section.</summary>
    public required ForwardedHeadersSettings ForwardedHeaders { get; init; }

    /// <summary>Whether HSTS covers subdomains: the <c>Hsts</c> section.</summary>
    public required HstsSettings Hsts { get; init; }

    /// <summary>The other sites that may read the answers of the endpoints that <c>AllowCrossOrigin</c>: the <c>Cors</c> section.</summary>
    public CrossOriginSettings CrossOrigin { get; init; } = new();

    /// <summary>How much the server keeps of the answers of the endpoints that <c>CacheAnswers</c>: the <c>OutputCache</c> section.</summary>
    public AnswerCacheSettings OutputCache { get; init; } = new();

    /// <summary>The rate limits: the <c>RateLimits</c> section.</summary>
    public required RateLimitSettings RateLimits { get; init; }

    /// <summary>
    /// A service's own rate limits, applied after the package's, so what it sets wins, such as its own
    /// <see cref="RateLimiterOptions.GlobalLimiter"/> in place of the limits of <see cref="RateLimits"/> on every request,
    /// or its own <see cref="RateLimiterOptions.OnRejected"/>; the policies it adds sit beside
    /// <see cref="Web.RateLimits.SignIn"/> and <see cref="Web.RateLimits.Costly"/>, which stay for the endpoints that
    /// require them, with the limit on the client's files. Null, unless set, applies the package's alone. Set, the
    /// <c>RateLimits</c> section may hold the service's own settings beside the package's, which
    /// <see cref="OwnRateLimitSettings"/> names.
    /// </summary>
    public Action<RateLimiterOptions>? OwnRateLimits { get; init; }

    /// <summary>
    /// The type a service binds its own settings in the <c>RateLimits</c> section to, beside <see cref="RateLimitSettings"/>,
    /// such as <c>typeof(MyRateLimits)</c>, so a key that neither has a property for still stops the start: a misspelled
    /// limit of either. Null, unless set, leaves the section unchecked when <see cref="OwnRateLimits"/> is set.
    /// </summary>
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
    public Type? OwnRateLimitSettings { get; init; }

    /// <summary>
    /// The largest request body Kestrel reads, in bytes: <c>Kestrel:Limits:MaxRequestBodySize</c>, ASP.NET's own key, or
    /// <see cref="DefaultMaxRequestBodyBytes"/>, a megabyte, unless set; never unlimited. An endpoint that takes more, such
    /// as an upload, says so itself with <c>[RequestSizeLimit]</c> or <c>.WithMetadata(new RequestSizeLimitAttribute(bytes))</c>.
    /// A larger body is answered 413. It is Kestrel's limit only, not IIS's or HTTP.sys's. It wins over a
    /// <c>ConfigureKestrel</c> registered before <c>AddWebDefaults</c>; set it here or by the key, not there.
    /// </summary>
    public long MaxRequestBodyBytes { get; init; } = DefaultMaxRequestBodyBytes;

    /// <summary>The largest request body Kestrel reads unless configuration or code says otherwise: a megabyte, ample for JSON.</summary>
    public static readonly long DefaultMaxRequestBodyBytes = 1024 * 1024;

    /// <summary>
    /// Exception types, beside <see cref="ServiceUnavailableException"/>, that mean a backend did not answer, such as
    /// <c>typeof(TimeoutException)</c> for a message bus whose requests throw it: an exception of one of them, or of a
    /// type derived from one, that no endpoint catches is answered 503, as a problem whose code is
    /// <see cref="ServiceUnavailableException.ProblemCode"/>, with no <c>Retry-After</c>, rather than 500. Empty unless set.
    /// </summary>
    public IReadOnlyList<Type> ServiceUnavailableExceptions { get; init; } = [];

    /// <summary>
    /// How the API writes and reads an enum's names, in its answers, request bodies and document, such as
    /// <see cref="JsonNamingPolicy.CamelCase"/> for <c>"pending"</c>. Null, unless set, keeps the names C# has, <c>"Pending"</c>.
    /// </summary>
    public JsonNamingPolicy? EnumNaming { get; init; }

    /// <summary>
    /// The types of the client's files that are compressed as they are served: <see cref="DefaultCompressedFileTypes"/>
    /// unless set, such as <c>web =&gt; web with { CompressedFileTypes = [.. web.CompressedFileTypes, "application/json"] }</c>
    /// for a site that serves JSON files of its own, such as a search index. The API's answers are not among them;
    /// <c>WebPipeline.CompressApi</c> decides those.
    /// </summary>
    public IReadOnlyList<string> CompressedFileTypes { get; init; } = DefaultCompressedFileTypes;

    /// <summary>The client's files compressed unless a service says otherwise: HTML, CSS, scripts and SVG, text that shrinks several times over.</summary>
    public static readonly IReadOnlyList<string> DefaultCompressedFileTypes = ClientPages.CompressedTypes;
}
