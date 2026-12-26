using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

// The fake responses have the shape of the examples in the Microsoft.App REST API reference.
public sealed class ArmContainerAppJobRunnerTests : IDisposable
{
    private const string Job = "/subscriptions/sub/resourceGroups/orders/providers/Microsoft.App/jobs/orders-migrations";
    private const string Execution = "orders-migrations-a1b2c3";
    private const string Start = $"POST {Job}/start?api-version=2025-07-01";
    private const string Status = $"GET {Job}/executions/{Execution}?api-version=2025-07-01";
    private const string Location = "https://management.azure.com/subscriptions/sub/providers/Microsoft.App/locations/eastus/containerappOperationResults/op1?api-version=2025-07-01";

    private readonly FakeTimeProvider _time = new();
    private readonly FakeResourceManager _azure = new();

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

    // Advances the fake clock while the runner waits, so that polling takes no real time.
    private async Task RunAsync()
    {
        using var http = new HttpClient(_azure, disposeHandler: false);
        var runner = new ArmContainerAppJobRunner(new HttpResourceManagerClient(http, new FixedCredentials()), _time, NullLogger<ArmContainerAppJobRunner>.Instance);
        var running = runner.RunAsync(Job, TestContext.Current.CancellationToken);
        for (var step = 0; !running.IsCompleted && step < 10_000; step++)
        {
            _time.Advance(ArmContainerAppJobRunner.PollInterval);
            // A short real delay lets the runner reach its next wait.
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, TestContext.Current.CancellationToken);
        }

        await running;
    }

    private static string Started() => $$"""{"name":"{{Execution}}","id":"{{Job}}/executions/{{Execution}}"}""";

    private static string Running(string status) =>
        $$$"""{"name":"{{{Execution}}}","id":"{{{Job}}}/executions/{{{Execution}}}","type":"Microsoft.App/jobs/executions","properties":{"status":"{{{status}}}","startTime":"2026-12-09T10:00:00Z"}}""";
}
