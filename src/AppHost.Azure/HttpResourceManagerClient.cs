using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Aspire.Hosting.Azure;
using Azure.Core;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Provides an <see cref="IResourceManagerClient"/> that uses the Azure Resource Manager REST API.</summary>
internal sealed class HttpResourceManagerClient : IResourceManagerClient
{
    /// <summary>The Microsoft.App API version that Aspire 17 deploys jobs with.</summary>
    internal const string ApiVersion = "2025-07-01";

    private const string Scope = "https://management.azure.com/.default";

    private static readonly Uri ResourceManager = new("https://management.azure.com");

    private readonly HttpClient _http;
    private readonly ITokenCredentialProvider _credentials;

    public HttpResourceManagerClient(HttpClient http, ITokenCredentialProvider credentials)
    {
        _http = http;
        _credentials = credentials;
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri uri, CancellationToken cancellationToken)
    {
        var token = await _credentials.TokenCredential.GetTokenAsync(new TokenRequestContext([Scope]), cancellationToken);
        using var request = new HttpRequestMessage(method, new Uri(ResourceManager, uri));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return await _http.SendAsync(request, cancellationToken);
    }

    public async Task<JsonDocument> GetAsync(string resourceId, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Get, AddressOf(resourceId), cancellationToken);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw await RefusalAsync(response, $"read '{resourceId}'", cancellationToken);
        }

        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
    }

    /// <summary>Gets the address of a resource, or of an action on one.</summary>
    internal static Uri AddressOf(string path) => new($"{path}?api-version={ApiVersion}", UriKind.Relative);

    // Azure's error body names the cause, such as a missing role, and holds no secret.
    internal static async Task<InvalidOperationException> RefusalAsync(HttpResponseMessage response, string what, CancellationToken cancellationToken) =>
        new($"Azure returned {(int)response.StatusCode} for a request to {what}; expected 200. {await response.Content.ReadAsStringAsync(cancellationToken)}");
}
