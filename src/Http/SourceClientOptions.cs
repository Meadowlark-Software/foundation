namespace Meadowlark.Foundation.Http;

/// <summary>Represents the identity, base address, retries, and limits of a client for a third-party source.</summary>
/// <remarks>
/// The defaults suit a public API or website read in the background. Several clients can share one instance.
/// </remarks>
public sealed record SourceClientOptions
{
    /// <summary>Gets the application name that starts the <c>User-Agent</c>, such as <c>Factor</c>.</summary>
    /// <remarks>It must be one word of letters, digits, and marks such as <c>-</c> and <c>.</c>, with no spaces.</remarks>
    public required string Product { get; init; }

    /// <summary>
    /// Gets the contact the source's owner can use to reach the application's operator, such as an email address or a URL.
    /// </summary>
    /// <remarks>
    /// Every request sends it, in the <c>User-Agent</c>'s comment. It must be printable ASCII, and any parentheses in it
    /// must be balanced.
    /// </remarks>
    public required string Contact { get; init; }

    /// <summary>
    /// Gets the base address of relative requests, such as <c>https://api.example.com/v1/</c>. The default is
    /// <see langword="null"/>, which requires each request to have an absolute address.
    /// </summary>
    /// <remarks>End it with a slash; otherwise, a relative address replaces its last segment.</remarks>
    public Uri? BaseAddress { get; init; }

    /// <summary>
    /// Gets the maximum number of retries after the first attempt fails. The default is 2; 0 sends each request once.
    /// </summary>
    public int Retries { get; init; } = 2;

    /// <summary>
    /// Gets the delay before the first retry, which approximately doubles for each later one. The default is 5 seconds.
    /// </summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the longest delay before a retry. The default is 30 seconds.</summary>
    /// <remarks>
    /// If a failed response has a <c>Retry-After</c> header, the retry waits as long as it asks. If it asks for longer than
    /// this delay, the response is returned without a retry.
    /// </remarks>
    public TimeSpan LongestRetryDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets the time the source has to start responding to one attempt. The default is 30 seconds.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the total time a request can take: its attempts, the delays between them, and reading the body. The default is 2
    /// minutes.
    /// </summary>
    /// <remarks>
    /// A request that takes longer throws <see cref="HttpRequestException"/>, whether the client buffers the body or the
    /// caller streams it. For a stream, the time includes what the caller does between reads, and a synchronous read that
    /// has started is not interrupted. Raise it for a source that sends large files. <see cref="HttpClient.Timeout"/> is not
    /// used.
    /// </remarks>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>Gets the maximum size of a response's body, in bytes. The default is 32 MB (33,554,432 bytes).</summary>
    /// <remarks>
    /// Reading past it throws <see cref="HttpRequestException"/>, whether the client buffers the body or the caller streams
    /// it. Raise it for a source that sends large files.
    /// </remarks>
    public long MaxResponseBytes { get; init; } = 32 * 1024 * 1024;

    /// <summary>
    /// Gets a value indicating whether the client may connect to a private address, such as <c>127.0.0.1</c> or
    /// <c>10.0.0.5</c>. The default is <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// By default, neither a source's address, nor a redirect, nor a link read from a source can make the service call
    /// another service on its own network. Set this for a source on a private network, or if requests go through an HTTP
    /// proxy on one. It applies to the client's own primary handler, not to one the service sets in its place.
    /// </remarks>
    public bool AllowsPrivateAddresses { get; init; }
}
