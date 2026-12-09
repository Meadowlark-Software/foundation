using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Aspire.Hosting.Azure;
using Azure.Core;
using Microsoft.Extensions.Logging;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>
/// Runs a Container Apps job through Azure Resource Manager's REST API, as the identity Aspire deploys with: starts an
/// execution, then asks for its status until it ends.
/// </summary>
internal sealed class ArmContainerAppJobRunner : IContainerAppJobRunner
{
    /// <summary>The Microsoft.App API version Aspire 17 deploys jobs with.</summary>
    internal const string ApiVersion = "2025-07-01";

    internal static readonly Uri ResourceManager = new("https://management.azure.com");

    /// <summary>How long between two questions about the execution's status.</summary>
    internal static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long an execution may take before the deploy stops waiting: Aspire gives a job's replica 30 minutes, and the
    /// platform a few more to start and stop it.
    /// </summary>
    internal static readonly TimeSpan Deadline = TimeSpan.FromMinutes(35);

    private const string Scope = "https://management.azure.com/.default";

    private readonly HttpClient _http;
    private readonly ITokenCredentialProvider _credentials;
    private readonly TimeProvider _time;
    private readonly ILogger<ArmContainerAppJobRunner> _logger;

    public ArmContainerAppJobRunner(
        HttpClient http, ITokenCredentialProvider credentials, TimeProvider time, ILogger<ArmContainerAppJobRunner> logger)
    {
        _http = http;
        _credentials = credentials;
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
                        $"The execution '{execution}' of '{jobId}' ended '{status}'; expected 'Succeeded'. Its logs are in the job's execution history.");
                case "Running" or "Processing" or "Unknown":
                    break;
                default:
                    throw new InvalidOperationException(
                        $"The execution '{execution}' of '{jobId}' is '{status}'; expected one of Running, Processing, Unknown, Succeeded, Failed, Stopped or Degraded.");
            }

            if (_time.GetUtcNow() - started >= Deadline)
            {
                throw new InvalidOperationException(
                    $"The execution '{execution}' of '{jobId}' is still '{status}' after {Deadline.TotalMinutes} minutes; expected it to have ended.");
            }

            await Task.Delay(PollInterval, _time, cancellationToken);
        }
    }

    // Azure answers 200 with the execution, or 202 with a Location to ask until it does.
    private async Task<string> StartAsync(string jobId, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Post, new Uri(ResourceManager, $"{jobId}/start?api-version={ApiVersion}"), cancellationToken);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return await ExecutionNameAsync(response, jobId, cancellationToken);
        }

        if (response.StatusCode != HttpStatusCode.Accepted || response.Headers.Location is not { } location)
        {
            throw await RefusalAsync(response, $"start '{jobId}'", cancellationToken);
        }

        while (true)
        {
            await Task.Delay(response.Headers.RetryAfter?.Delta ?? PollInterval, _time, cancellationToken);
            using var poll = await SendAsync(HttpMethod.Get, location, cancellationToken);
            if (poll.StatusCode == HttpStatusCode.OK)
            {
                return await ExecutionNameAsync(poll, jobId, cancellationToken);
            }

            if (poll.StatusCode != HttpStatusCode.Accepted)
            {
                throw await RefusalAsync(poll, $"start '{jobId}'", cancellationToken);
            }
        }
    }

    private async Task<string> StatusAsync(string jobId, string execution, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            HttpMethod.Get, new Uri(ResourceManager, $"{jobId}/executions/{execution}?api-version={ApiVersion}"), cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw await RefusalAsync(response, $"read the execution '{execution}' of '{jobId}'", cancellationToken);
        }

        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return body.RootElement.TryGetProperty("properties", out var properties)
               && properties.TryGetProperty("status", out var status)
               && status.GetString() is { } value
            ? value
            : throw new InvalidOperationException($"The execution '{execution}' of '{jobId}' has no properties.status; expected its running state.");
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri uri, CancellationToken cancellationToken)
    {
        var token = await _credentials.TokenCredential.GetTokenAsync(new TokenRequestContext([Scope]), cancellationToken);
        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return await _http.SendAsync(request, cancellationToken);
    }

    private static async Task<string> ExecutionNameAsync(HttpResponseMessage response, string jobId, CancellationToken cancellationToken)
    {
        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return body.RootElement.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"Azure started '{jobId}' but named no execution; expected its name.");
    }

    // Azure's error body names the cause, such as a missing role, and holds no secret.
    private static async Task<InvalidOperationException> RefusalAsync(HttpResponseMessage response, string what, CancellationToken cancellationToken) =>
        new($"Azure answered {(int)response.StatusCode} when asked to {what}; expected 200. {await response.Content.ReadAsStringAsync(cancellationToken)}");
}
