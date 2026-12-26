using System.Net;
using System.Text;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

// Answers Azure Resource Manager requests, and records each with the token it carried.
internal sealed class FakeResourceManager : HttpMessageHandler
{
    private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _answers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<HttpResponseMessage>> _always = new(StringComparer.Ordinal);

    public List<string> Asked { get; } = [];

    public List<string?> Tokens { get; } = [];

    public void Answer(string request, HttpStatusCode status, string body, string? location = null)
    {
        if (!_answers.TryGetValue(request, out var answers))
        {
            _answers[request] = answers = new Queue<Func<HttpResponseMessage>>();
        }

        answers.Enqueue(() => Response(status, body, location));
    }

    public void AnswerAlways(string request, HttpStatusCode status, string body) =>
        _always[request] = () => Response(status, body, null);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        var asked = $"{request.Method} {(uri.AbsolutePath.Contains("/locations/", StringComparison.Ordinal) ? uri.AbsoluteUri : uri.PathAndQuery)}";
        Asked.Add(asked);
        Tokens.Add(request.Headers.Authorization?.ToString());
        if (_answers.TryGetValue(asked, out var answers) && answers.TryDequeue(out var answer))
        {
            return Task.FromResult(answer());
        }

        return _always.TryGetValue(asked, out var always)
            ? Task.FromResult(always())
            : throw new InvalidOperationException($"Nothing answers {asked}.");
    }

    private static HttpResponseMessage Response(HttpStatusCode status, string body, string? location)
    {
        var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (location is not null)
        {
            response.Headers.Location = new Uri(location);
        }

        return response;
    }
}
