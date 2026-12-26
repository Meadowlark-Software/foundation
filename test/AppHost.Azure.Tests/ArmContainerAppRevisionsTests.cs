using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

// The fake responses have the shape of the examples in the Microsoft.App REST API reference.
public sealed class ArmContainerAppRevisionsTests : IDisposable
{
    private const string Apps = "/subscriptions/sub/resourceGroups/orders/providers/Microsoft.App/containerApps";
    private const string Api = $"{Apps}/orders-api";
    private const string Worker = $"{Apps}/orders-worker";
    private const string Old = "revision--0000001";
    private const string New = "revision--0000002";

    private readonly FakeTimeProvider _time = new();
    private readonly FakeResourceManager _azure = new();

    public void Dispose() => _azure.Dispose();

    [Fact]
    public async Task ItWaitsUntilEveryAppsNewestRevisionIsReadyAndAsksNoMoreAboutAReadyOne()
    {
        AppAnswers(Api, latest: New, ready: New, state: "Running");
        AppAnswers(Worker, latest: New, ready: Old, state: "Processing");
        AppAnswers(Worker, latest: New, ready: New, state: "Running");

        await WaitAsync(Api, Worker);

        Assert.Equal([Get(Api), Get($"{Api}/revisions/{New}"), Get(Worker), Get($"{Worker}/revisions/{New}"), Get(Worker), Get($"{Worker}/revisions/{New}")], _azure.Asked);
        Assert.All(_azure.Tokens, token => Assert.Equal("Bearer deploy-token", token));
    }

    // A deployment once passed although the worker's new revision refused a setting and never ran.
    [Theory]
    [InlineData("Failed")]
    [InlineData("ActivationFailed")]
    public async Task ARevisionThatFailsToStartStopsTheDeployAtOnceAndNamesTheOneStillServing(string state)
    {
        AppAnswers(Worker, latest: New, ready: Old, state);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => WaitAsync(Worker));

        Assert.Contains($"'{New}' of '{Worker}' is '{state}', and '{Old}' still serves", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFirstRevisionThatFailsHasNoOtherToName()
    {
        AppAnswers(Worker, latest: New, ready: null, "ActivationFailed");

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => WaitAsync(Worker));

        Assert.DoesNotContain("still serves", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARevisionNotReadyAtTheDeadlineStopsTheDeployAndOnlyTheAppsStillWaitingAreNamed()
    {
        AppAnswers(Api, latest: New, ready: New, state: "Running");
        _azure.AnswerAlways(Get(Worker), HttpStatusCode.OK, App(New, Old));
        _azure.AnswerAlways(Get($"{Worker}/revisions/{New}"), HttpStatusCode.OK, Revision("Activating"));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => WaitAsync(Api, Worker));

        Assert.Contains($"after 10 minutes: '{Worker}' ('{New}' is 'Activating')", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Api, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARefusalStopsTheDeployWithAzuresReason()
    {
        _azure.Answer(Get(Api), HttpStatusCode.Forbidden, """{"error":{"code":"AuthorizationFailed"}}""");

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => WaitAsync(Api));

        Assert.Contains("403", failure.Message, StringComparison.Ordinal);
        Assert.Contains("AuthorizationFailed", failure.Message, StringComparison.Ordinal);
    }

    // Advances the fake clock while it waits, so that polling takes no real time.
    private async Task WaitAsync(params string[] apps)
    {
        using var http = new HttpClient(_azure, disposeHandler: false);
        var revisions = new ArmContainerAppRevisions(
            new HttpResourceManagerClient(http, new FixedCredentials()), _time, NullLogger<ArmContainerAppRevisions>.Instance);
        var waiting = revisions.WaitUntilReadyAsync(apps, TestContext.Current.CancellationToken);
        for (var step = 0; !waiting.IsCompleted && step < 10_000; step++)
        {
            _time.Advance(ArmContainerAppRevisions.PollInterval);
            // A short real delay lets it reach its next wait.
            await Task.Delay(TimeSpan.FromMilliseconds(1), TimeProvider.System, TestContext.Current.CancellationToken);
        }

        await waiting;
    }

    private void AppAnswers(string app, string latest, string? ready, string state)
    {
        _azure.Answer(Get(app), HttpStatusCode.OK, App(latest, ready));
        _azure.Answer(Get($"{app}/revisions/{latest}"), HttpStatusCode.OK, Revision(state));
    }

    private static string Get(string resource) => $"GET {resource}?api-version=2025-07-01";

    // Azure leaves out latestReadyRevisionName until a revision has been ready.
    private static string App(string latest, string? ready) =>
        $$$"""{"properties":{"provisioningState":"Succeeded","latestRevisionName":"{{{latest}}}"{{{(ready is null ? "" : $",\"latestReadyRevisionName\":\"{ready}\"")}}}}}""";

    private static string Revision(string state) =>
        $$$"""{"properties":{"active":true,"provisioningState":"Provisioned","runningState":"{{{state}}}"}}""";
}
