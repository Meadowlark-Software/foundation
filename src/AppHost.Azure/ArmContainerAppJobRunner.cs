using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// Provides an <see cref="IContainerAppJobRunner"/> that asks Azure Resource Manager.
/// </summary>
internal sealed class ArmContainerAppJobRunner : IContainerAppJobRunner
{
    /// <summary>The interval between requests for the execution's status.</summary>
    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    /// The maximum time to wait for an execution: the 30 minutes Aspire gives a job's replica, plus five for the
    /// platform to start and stop it.
    /// </summary>
    internal static readonly TimeSpan Deadline = TimeSpan.FromMinutes(35);

    private readonly IResourceManagerClient _azure;
    private readonly TimeProvider _time;
    private readonly ILogger<ArmContainerAppJobRunner> _logger;

    public ArmContainerAppJobRunner(IResourceManagerClient azure, TimeProvider time, ILogger<ArmContainerAppJobRunner> logger)
    {
        _azure = azure;
        _time = time;
        _logger = logger;
    }

    public async Task RunAsync(string jobId, CancellationToken cancellationToken)
    {
        var started = _time.GetUtcNow();
        var execution = await StartAsync(jobId, cancellationToken);
        _logger.LogInformation("Started {Execution} of {Job}; waiting for it to succeed.", execution, jobId);

        while (true)
        {
            var status = await StatusAsync(jobId, execution, cancellationToken);
            switch (status)
            {
                case "Succeeded":
                    _logger.LogInformation("{Execution} of {Job} succeeded.", execution, jobId);
                    return;
                case "Failed" or "Stopped" or "Degraded":
                    throw new InvalidOperationException(
                        $"The execution '{execution}' of '{jobId}' ended '{status}'; expected 'Succeeded'. See its logs in the job's execution history.");
                case "Running" or "Processing" or "Unknown":
                    break;
                default:
                    throw new InvalidOperationException(
                        $"The execution '{execution}' of '{jobId}' is '{status}'; expected Running, Processing, Unknown, Succeeded, Failed, Stopped, or Degraded.");
            }

            if (_time.GetUtcNow() - started >= Deadline)
            {
                throw new InvalidOperationException(
                    $"The execution '{execution}' of '{jobId}' is still '{status}' after {Deadline.TotalMinutes} minutes.");
            }

            await Task.Delay(PollInterval, _time, cancellationToken);
        }
    }

    // Azure returns 200 with the execution, or 202 with a Location to poll until it returns 200.
    private async Task<string> StartAsync(string jobId, CancellationToken cancellationToken)
    {
        using var response = await _azure.SendAsync(HttpMethod.Post, HttpResourceManagerClient.AddressOf($"{jobId}/start"), cancellationToken);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return await ExecutionNameAsync(response, jobId, cancellationToken);
        }

        if (response.StatusCode != HttpStatusCode.Accepted || response.Headers.Location is not { } location)
        {
            throw await HttpResourceManagerClient.RefusalAsync(response, $"start '{jobId}'", cancellationToken);
        }

        while (true)
        {
            await Task.Delay(response.Headers.RetryAfter?.Delta ?? PollInterval, _time, cancellationToken);
            using var poll = await _azure.SendAsync(HttpMethod.Get, location, cancellationToken);
            if (poll.StatusCode == HttpStatusCode.OK)
            {
                return await ExecutionNameAsync(poll, jobId, cancellationToken);
            }

            if (poll.StatusCode != HttpStatusCode.Accepted)
            {
                throw await HttpResourceManagerClient.RefusalAsync(poll, $"start '{jobId}'", cancellationToken);
            }
        }
    }

    private async Task<string> StatusAsync(string jobId, string execution, CancellationToken cancellationToken)
    {
        using var body = await _azure.GetAsync($"{jobId}/executions/{execution}", cancellationToken);
        return body.RootElement.TryGetProperty("properties", out var properties)
               && properties.TryGetProperty("status", out var status)
               && status.GetString() is { } value
            ? value
            : throw new InvalidOperationException($"Azure returned no 'properties.status' for the execution '{execution}' of '{jobId}'.");
    }

    private static async Task<string> ExecutionNameAsync(HttpResponseMessage response, string jobId, CancellationToken cancellationToken)
    {
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return body.RootElement.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Azure started '{jobId}' but returned no execution name.");
    }
}
