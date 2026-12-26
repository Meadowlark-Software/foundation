using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// Provides an <see cref="IContainerAppRevisions"/> that asks Azure Resource Manager.
/// </summary>
internal sealed class ArmContainerAppRevisions : IContainerAppRevisions
{
    /// <summary>The interval between requests for the revisions' states.</summary>
    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    /// <summary>The maximum time to wait for every revision, which includes pulling its image.</summary>
    internal static readonly TimeSpan Deadline = TimeSpan.FromMinutes(10);

    private readonly IResourceManagerClient _azure;
    private readonly TimeProvider _time;
    private readonly ILogger<ArmContainerAppRevisions> _logger;

    public ArmContainerAppRevisions(IResourceManagerClient azure, TimeProvider time, ILogger<ArmContainerAppRevisions> logger)
    {
        _azure = azure;
        _time = time;
        _logger = logger;
    }

    public async Task WaitUntilReadyAsync(IReadOnlyList<string> appIds, CancellationToken cancellationToken)
    {
        var started = _time.GetTimestamp();
        var waiting = appIds;
        while (true)
        {
            var states = new List<(string AppId, string State)>();
            foreach (var appId in waiting)
            {
                if (await UnreadyStateAsync(appId, cancellationToken) is { } state)
                {
                    states.Add((appId, state));
                }
            }

            if (states.Count == 0)
            {
                return;
            }

            if (_time.GetElapsedTime(started) >= Deadline)
            {
                throw new InvalidOperationException(
                    $"These container apps do not run their newest revision after {Deadline.TotalMinutes} minutes: "
                    + $"{string.Join("; ", states.Select(state => $"'{state.AppId}' ({state.State})"))}. See the revisions' logs in the Azure portal.");
            }

            waiting = [.. states.Select(state => state.AppId)];
            await Task.Delay(PollInterval, _time, cancellationToken);
        }
    }

    // Returns null once the newest revision is ready. Any state but a failure is waited out, even one Azure does not
    // document, because the deadline ends the wait.
    private async Task<string?> UnreadyStateAsync(string appId, CancellationToken cancellationToken)
    {
        using var app = await _azure.GetAsync(appId, cancellationToken);
        if (PropertyOf(app, "latestRevisionName") is not { } latest)
        {
            return "no revision yet";
        }

        var ready = PropertyOf(app, "latestReadyRevisionName");
        using var revision = await _azure.GetAsync($"{appId}/revisions/{latest}", cancellationToken);
        var state = PropertyOf(revision, "runningState") ?? "Unknown";
        if (state is "Failed" or "ActivationFailed")
        {
            throw new InvalidOperationException(
                $"The newest revision '{latest}' of '{appId}' is '{state}'"
                + (ready is null || ready == latest ? ". " : $", and '{ready}' still serves. ")
                + "See the revision's logs in the Azure portal.");
        }

        if (ready != latest)
        {
            return $"'{latest}' is '{state}'";
        }

        _logger.LogInformation("{App} runs its newest revision, {Revision}.", appId, latest);
        return null;
    }

    private static string? PropertyOf(JsonDocument resource, string name) =>
        resource.RootElement.TryGetProperty("properties", out var properties)
        && properties.TryGetProperty(name, out var value)
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;
}
