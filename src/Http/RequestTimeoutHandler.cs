namespace Meadowlark.Foundation.Http;

// HttpClient's own timeout throws a cancellation, and turns any other exception into one once its time has passed. It also
// does not cover a body that the caller streams.

/// <summary>Represents the limit on how long a request takes, with its retries and with reading its body.</summary>
internal sealed class RequestTimeoutHandler : DelegatingHandler
{
    private readonly TimeSpan _timeout;
    private readonly TimeProvider _time;

    public RequestTimeoutHandler(TimeSpan timeout, TimeProvider time)
    {
        _timeout = timeout;
        _time = time;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Only the host, because the rest of the address may hold a key.
        var limit = new TimeLimit(_timeout, _time, $"{request.RequestUri?.Host} did not finish answering within {_timeout.TotalSeconds} seconds.");
        request.Options.Set(TimeLimit.OfRequest, limit);
        return limit.RunAsync(token => new ValueTask<HttpResponseMessage>(base.SendAsync(request, token)), cancellationToken).AsTask();
    }
}
