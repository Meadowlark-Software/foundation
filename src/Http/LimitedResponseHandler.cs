namespace Meadowlark.Foundation.Http;

// HttpClient's own limit covers only a body it buffers, not one its caller streams.
internal sealed class LimitedResponseHandler : DelegatingHandler
{
    private readonly long _maxBytes;

    public LimitedResponseHandler(long maxBytes) => _maxBytes = maxBytes;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.Content = new LimitedContent(response.Content, request.RequestUri?.Host, _maxBytes);
        return response;
    }
}
