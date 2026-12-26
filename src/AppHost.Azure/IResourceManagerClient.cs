using System.Text.Json;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Defines methods that send requests to Azure Resource Manager as the identity that Aspire deploys with.</summary>
internal interface IResourceManagerClient
{
    /// <summary>Sends a request and returns the response, whatever its status.</summary>
    /// <param name="method">The request's method.</param>
    /// <param name="uri">The address, either absolute or relative to Azure Resource Manager, including its <c>api-version</c>.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the response.</returns>
    Task<HttpResponseMessage> SendAsync(HttpMethod method, Uri uri, CancellationToken cancellationToken);

    /// <summary>Reads a resource.</summary>
    /// <param name="resourceId">The resource's ID, starting with <c>/subscriptions/</c>.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the resource's JSON.</returns>
    /// <exception cref="InvalidOperationException">Azure did not return the resource.</exception>
    Task<JsonDocument> GetAsync(string resourceId, CancellationToken cancellationToken);
}
