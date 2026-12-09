using System.Net;
using System.Text;
using Aspire.Hosting.Azure;
using Azure.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

/// <summary>
/// How the deploy runs the migration job: what it asks Azure Resource Manager, and when it stops waiting. Azure's answers
/// are shaped as the Microsoft.App REST API's own examples are.
/// </summary>
public sealed class ArmContainerAppJobRunnerTests : IDisposable
{
    private const string Job = "/subscriptions/sub/resourceGroups/orders/providers/Microsoft.App/jobs/orders-migrations";
    private const string Execution = "orders-migrations-a1b2c3";
    private const string Start = $"POST {Job}/start?api-version=2025-07-01";
    private const string Status = $"GET {Job}/executions/{Execution}?api-version=2025-07-01";
    private const string Location = "https://management.azure.com/subscriptions/sub/providers/Microsoft.App/locations/eastus/containerappOperationResults/op1?api-version=2025-07-01";

    private readonly FakeTimeProvider _time = new();
    private readonly Azure _azure = new();

    public void Dispose() => _azure.Dispose();

    [Fact]
    public async Task ItStartsTheJobThenWaitsForItsExecutionToSucceed()
    {
        _azure.Answer(Start, HttpStatusCode.OK, Started());
        _azure.Answer(Status, HttpStatusCode.OK, Running("Running"));
        _azure.Answer(Status, HttpStatusCode.OK, Running("Processing"));
        _azure.Answer(Status, HttpStatusCode.OK, Running("Succeeded"));

        await RunAsync();

        Assert.Equal([Start, Status, Status, Status], _azure.Asked);
        Assert.All(_azure.Tokens, token => Assert.Equal("Bearer deploy-token", token));
    }

    [Fact]
    public async Task AnAcceptedStartIsAskedAfterUntilItNamesTheExecution()
    {
        _azure.Answer(Start, HttpStatusCode.Accepted, "", Location);
        _azure.Answer($"GET {Location}", HttpStatusCode.Accepted, "", Location);
        _azure.Answer($"GET {Location}", HttpStatusCode.OK, Started());
        _azure.Answer(Status, HttpStatusCode.OK, Running("Succeeded"));

        await RunAsync();

        Assert.Equal([Start, $"GET {Location}", $"GET {Location}", Status], _azure.Asked);
    }

    [Theory]
    [InlineData("Failed")]
    [InlineData("Stopped")]
    [InlineData("Degraded")]
    public async Task AnExecutionThatEndsOtherwiseStopsTheDeploy(string status)
    {
        _azure.Answer(Start, HttpStatusCode.OK, Started());
        _azure.Answer(Status, HttpStatusCode.OK, Running(status));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);

        Assert.Contains($"ended '{status}'", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStatusAzureDoesNotDocumentStopsTheDeploy()
    {
        _azure.Answer(Start, HttpStatusCode.OK, Started());
        _azure.Answer(Status, HttpStatusCode.OK, Running("Paused"));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);

        Assert.Contains("'Paused'", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusedStartStopsTheDeployWithAzuresReason()
    {
        _azure.Answer(Start, HttpStatusCode.Forbidden, """{"error":{"code":"AuthorizationFailed"}}""");

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);

        Assert.Contains("403", failure.Message, StringComparison.Ordinal);
        Assert.Contains("AuthorizationFailed", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnExecutionStillRunningAtTheDeadlineStopsTheDeploy()
    {
        _azure.Answer(Start, HttpStatusCode.OK, Started());
        _azure.AnswerAlways(Status, HttpStatusCode.OK, Running("Running"));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(RunAsync);

        Assert.Contains("still 'Running' after 35 minutes", failure.Message, StringComparison.Ordinal);
    }

    // Moves the fake clock on while the runner waits, so its polling takes no real time.
    private async Task RunAsync()
    {
        using var http = new HttpClient(_azure, disposeHandler: false);
        var runner = new ArmContainerAppJobRunner(http, new Credentials(), _time, NullLogger<ArmContainerAppJobRunner>.Instance);
        var running = runner.RunAsync(Job, TestContext.Current.CancellationToken);
        for (var step = 0; !running.IsCompleted && step < 10_000; step++)
        {
            _time.Advance(ArmContainerAppJobRunner.PollInterval);
            // A real moment, for the runner to go on to its next wait.
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, TestContext.Current.CancellationToken);
        }

        await running;
    }

    private static string Started() => $$"""{"name":"{{Execution}}","id":"{{Job}}/executions/{{Execution}}"}""";

    private static string Running(string status) =>
        $$$"""{"name":"{{{Execution}}}","id":"{{{Job}}}/executions/{{{Execution}}}","type":"Microsoft.App/jobs/executions","properties":{"status":"{{{status}}}","startTime":"2026-12-09T10:00:00Z"}}""";

    private sealed class Credentials : ITokenCredentialProvider
    {
        public TokenCredential TokenCredential { get; } = new Fixed();

        private sealed class Fixed : TokenCredential
        {
            public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
                new("deploy-token", DateTimeOffset.MaxValue);

            public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
                ValueTask.FromResult(GetToken(requestContext, cancellationToken));
        }
    }

    // Azure Resource Manager as the runner sees it: each request is answered in turn by the next answer given for it.
    private sealed class Azure : HttpMessageHandler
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
            var asked = $"{request.Method} {(uri.AbsoluteUri.StartsWith(Location, StringComparison.Ordinal) ? uri.AbsoluteUri : uri.PathAndQuery)}";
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
}
