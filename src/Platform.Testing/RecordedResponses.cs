using System.Net;
using System.Text;

namespace Meadowlark.Foundation.Platform.Testing;

/// <summary>Represents the network a client calls, answering with responses a test recorded or wrote.</summary>
/// <remarks>
/// Use it as an <see cref="HttpClient"/>'s handler, or as a registered client's primary handler, so the client's own
/// handlers run too. It is safe to use from several threads.
/// </remarks>
public sealed class RecordedResponses : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Queue<Func<RecordedRequest, HttpResponseMessage>>> _answers = new(StringComparer.Ordinal);
    private readonly List<RecordedRequest> _requests = [];

    /// <summary>Gets the requests received so far, in order, including any with no answer.</summary>
    public IReadOnlyList<RecordedRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>Answers requests to an address with 200 and a body.</summary>
    /// <param name="address">The full address, including any query, such as <c>https://api.example.com/prices?page=2</c>.</param>
    /// <param name="body">The body, such as the text of a response kept in the repository.</param>
    /// <param name="mediaType">The body's media type. The default is <c>application/json</c>.</param>
    /// <returns>This instance, for chaining.</returns>
    /// <remarks>See <see cref="Answer(string, Func{RecordedRequest, HttpResponseMessage})"/> for an address answered more than once.</remarks>
    public RecordedResponses Answer(string address, string body, string mediaType = "application/json") =>
        Answer(address, _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, mediaType) });

    /// <summary>Answers requests to an address with a status and no body.</summary>
    /// <param name="address">The full address, including any query.</param>
    /// <param name="status">The response's status, such as <see cref="HttpStatusCode.NotFound"/>.</param>
    /// <returns>This instance, for chaining.</returns>
    /// <remarks>See <see cref="Answer(string, Func{RecordedRequest, HttpResponseMessage})"/> for an address answered more than once.</remarks>
    public RecordedResponses Answer(string address, HttpStatusCode status) => Answer(address, _ => new HttpResponseMessage(status));

    /// <summary>Answers requests to an address with what a function returns, such as one that compares an <c>ETag</c>.</summary>
    /// <param name="address">The full address, including any query.</param>
    /// <param name="answer">
    /// The function that makes a new response for each request. It may throw, such as an <see cref="HttpRequestException"/>
    /// for a source that cannot be reached.
    /// </param>
    /// <returns>This instance, for chaining.</returns>
    /// <remarks>
    /// An address given several answers gives them in order, one to a request, and then repeats the last, so a test can fail
    /// the first attempt and answer the second.
    /// </remarks>
    public RecordedResponses Answer(string address, Func<RecordedRequest, HttpResponseMessage> answer)
    {
        var key = new Uri(address, UriKind.Absolute).AbsoluteUri;
        lock (_gate)
        {
            if (!_answers.TryGetValue(key, out var answers))
            {
                answers = new Queue<Func<RecordedRequest, HttpResponseMessage>>();
                _answers.Add(key, answers);
            }

            answers.Enqueue(answer);
        }

        return this;
    }

    /// <summary>Returns the next answer for the request's address.</summary>
    /// <param name="request">The request to answer.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the response.</returns>
    /// <exception cref="InvalidOperationException">The address has no answer.</exception>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        // HttpClient refuses a request with no address before it reaches a handler.
        var received = new RecordedRequest { Method = request.Method, Address = request.RequestUri!, Headers = request.Headers, Body = body };
        var response = NextAnswer(received)(received);

        // The real handler sets it, and code that reads the final address relies on it.
        response.RequestMessage ??= request;
        return response;
    }

    private Func<RecordedRequest, HttpResponseMessage> NextAnswer(RecordedRequest received)
    {
        lock (_gate)
        {
            _requests.Add(received);
            if (_answers.TryGetValue(received.Address.AbsoluteUri, out var answers))
            {
                return answers.Count > 1 ? answers.Dequeue() : answers.Peek();
            }

            var known = _answers.Count == 0 ? "none" : string.Join(", ", _answers.Keys.Order(StringComparer.Ordinal));
            throw new InvalidOperationException($"No answer is recorded for {received.Address.AbsoluteUri}. Recorded: {known}.");
        }
    }
}
