using System.Net;
using Meadowlark.Foundation.Platform.Testing;

namespace Meadowlark.Foundation.Platform.Tests;

public sealed class RecordedResponsesTests : IDisposable
{
    private const string FirstPage = "https://api.example.test/prices?page=1";
    private const string SecondPage = "https://api.example.test/prices?page=2";
    private const string Body = """{"price":3}""";

    private readonly RecordedResponses _network = new();
    private readonly HttpClient _client;

    public RecordedResponsesTests() => _client = new HttpClient(_network);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _client.Dispose();
        _network.Dispose();
    }

    [Fact]
    public async Task AnAddressIsAnsweredWithItsBodyAndMediaType()
    {
        _network.Answer(FirstPage, Body);

        using var response = await _client.GetAsync(new Uri(FirstPage), Token);

        Assert.Equal(Body, await response.Content.ReadAsStringAsync(Token));
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(FirstPage, response.RequestMessage?.RequestUri?.AbsoluteUri);
    }

    [Fact]
    public async Task SeveralAnswersAreGivenInOrderAndTheLastRepeats()
    {
        _network.Answer(FirstPage, HttpStatusCode.ServiceUnavailable).Answer(FirstPage, HttpStatusCode.OK);

        var statuses = new List<HttpStatusCode>();
        for (var request = 0; request < 3; request++)
        {
            using var response = await _client.GetAsync(new Uri(FirstPage), Token);
            statuses.Add(response.StatusCode);
        }

        Assert.Equal([HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK, HttpStatusCode.OK], statuses);
    }

    [Fact]
    public async Task AnAddressWithNoAnswerFailsAndNamesItAndThoseThatHaveOne()
    {
        _network.Answer(FirstPage, Body);

        var problem = await Assert.ThrowsAsync<InvalidOperationException>(() => _client.GetAsync(new Uri(SecondPage), Token));

        Assert.Equal($"No answer is recorded for '{SecondPage}'. Recorded addresses: {FirstPage}.", problem.Message);
        Assert.Equal(SecondPage, Assert.Single(_network.Requests).Address.AbsoluteUri);
    }

    [Fact]
    public async Task ARequestsMethodHeadersAndBodyCanBeReadAfterItIsAnswered()
    {
        _network.Answer(FirstPage, HttpStatusCode.NoContent);

        using (var request = new HttpRequestMessage(HttpMethod.Post, FirstPage) { Content = new StringContent(Body) })
        {
            request.Headers.Add("If-None-Match", "\"v1\"");
            using var response = await _client.SendAsync(request, Token);
        }

        var received = Assert.Single(_network.Requests);
        Assert.Equal(HttpMethod.Post, received.Method);
        Assert.Equal("\"v1\"", Assert.Single(received.Headers.IfNoneMatch).Tag);
        Assert.Equal(Body, received.Body);
    }
}
