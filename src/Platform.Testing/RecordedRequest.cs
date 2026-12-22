using System.Net.Http.Headers;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents a request that <see cref="RecordedResponses"/> received.</summary>
public sealed record RecordedRequest
{
    /// <summary>Gets the request's method.</summary>
    public required HttpMethod Method { get; init; }

    /// <summary>Gets the full address the request was sent to.</summary>
    public required Uri Address { get; init; }

    /// <summary>Gets the request's headers, including those the client adds to every request.</summary>
    public required HttpRequestHeaders Headers { get; init; }

    /// <summary>Gets the request's body as text, or an empty string if it had none.</summary>
    public required string Body { get; init; }
}
