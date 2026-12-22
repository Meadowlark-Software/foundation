namespace Meadowlark.Foundation.Http;

/// <summary>Represents how a service introduces itself to a third-party source, and how patiently it asks.</summary>
/// <remarks>
/// The defaults suit a public API or website read in the background. One instance can be given to several clients, each
/// for its own source.
/// </remarks>
public sealed record SourceClientOptions
{
    /// <summary>Gets the name of the application the <c>User-Agent</c> starts with, such as <c>Factor</c>.</summary>
    /// <remarks>It is one word, as HTTP requires: letters, digits, and marks such as <c>-</c> and <c>.</c>, with no spaces.</remarks>
    public required string Product { get; init; }

    /// <summary>
    /// Gets how the source's owner can reach whoever runs the application, such as an email address or a page's URL.
    /// </summary>
    /// <remarks>
    /// Every request sends it, in the <c>User-Agent</c>'s comment. It is printable ASCII, and any parentheses in it are
    /// balanced.
    /// </remarks>
    public required string Contact { get; init; }

    /// <summary>
    /// Gets the address that relative request addresses start from, such as <c>https://api.example.com/v1/</c>. The default is
    /// <see langword="null"/>, for a client whose requests each have a full address.
    /// </summary>
    /// <remarks>End it with a slash; without one, its last segment is replaced rather than extended.</remarks>
    public Uri? BaseAddress { get; init; }

    /// <summary>
    /// Gets how many more times a request is sent after an attempt fails. The default is 2; 0 sends each request once.
    /// </summary>
    public int Retries { get; init; } = 2;

    /// <summary>
    /// Gets the wait before the first retry, which about doubles for each one after it. The default is 5 seconds.
    /// </summary>
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets the longest wait before a retry. The default is 30 seconds.</summary>
    /// <remarks>
    /// A failed response whose <c>Retry-After</c> asks for a shorter wait is waited for as it asks; one that asks for a longer
    /// wait is returned without a retry.
    /// </remarks>
    public TimeSpan LongestRetryDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Gets how long the source has to start answering one attempt. The default is 30 seconds.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets how long a request may take in all: its attempts, the waits between them, and reading the body unless the
    /// request asks for the headers only. The default is 2 minutes.
    /// </summary>
    /// <remarks>This is the client's <see cref="HttpClient.Timeout"/>, so running out throws as that does.</remarks>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromMinutes(2);
}
