namespace Meadowlark.Foundation.Http;

// HttpClient's own limits cover only a body it buffers, not one its caller streams.
internal sealed class LimitedResponseHandler : DelegatingHandler
{
    private readonly long _maxBytes;

    public LimitedResponseHandler(long maxBytes) => _maxBytes = maxBytes;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        request.Options.TryGetValue(TimeLimit.OfRequest, out var time);
        response.Content = new LimitedContent(response.Content, request.RequestUri?.Host, _maxBytes, time);
        return response;
    }
}
