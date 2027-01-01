namespace Meadowlark.Foundation.Http;

// The resilience library's timeout throws its own exception type, which a caller that catches HttpRequestException misses.
internal sealed class AttemptTimeoutHandler : DelegatingHandler
{
    private readonly TimeSpan _timeout;
    private readonly TimeProvider _time;

    public AttemptTimeoutHandler(TimeSpan timeout, TimeProvider time)
    {
        _timeout = timeout;
        _time = time;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Only the host, because the rest of the address may hold a key.
        var limit = new TimeLimit(_timeout, _time, $"{request.RequestUri?.Host} did not start answering within {_timeout.TotalSeconds} seconds.");
        return limit.RunAsync(token => new ValueTask<HttpResponseMessage>(base.SendAsync(request, token)), cancellationToken).AsTask();
    }
}
