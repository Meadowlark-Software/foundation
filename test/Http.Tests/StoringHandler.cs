namespace Meadowlark.Foundation.Http.Tests;

/// <summary>Represents a cache, which reads each body before the client does.</summary>
internal sealed class StoringHandler : DelegatingHandler
{
    public byte[]? Stored { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        Stored = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return response;
    }
}
