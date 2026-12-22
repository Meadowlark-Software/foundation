namespace Meadowlark.Foundation.Http;

// The resilience library's timeout throws an exception of its own, which a caller that catches HttpRequestException misses.
internal sealed class AttemptTimeoutHandler : DelegatingHandler
{
    private readonly TimeSpan _timeout;
    private readonly TimeProvider _time;

    public AttemptTimeoutHandler(TimeSpan timeout, TimeProvider time)
    {
        _timeout = timeout;
        _time = time;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(_timeout, _time);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token, cancellationToken);
        try
        {
            return await base.SendAsync(request, either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            // Only the host, because the rest of the address may hold a key.
            throw new HttpRequestException($"{request.RequestUri?.Host} did not start answering within {_timeout.TotalSeconds} seconds.", canceled);
        }
    }
}
