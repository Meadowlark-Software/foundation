using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>The host names a service published to Azure Container Apps answers for.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class AzureAllowedHostsBuilderExtensions
{
    internal const string AllowedHostsVariable = "AllowedHosts";

    /// <summary>The endpoint whose host Azure gives the app, the one Aspire publishes as the container app's ingress.</summary>
    internal const string EndpointName = "http";

    /// <summary>
    /// Published to Azure Container Apps, sets <c>AllowedHosts</c> to the host name Azure gives the service's container
    /// app, such as <c>orders-api.&lt;environment's domain&gt;</c>, followed by <paramref name="otherHosts"/>, separated
    /// by <c>;</c>. Run here, or published anywhere else, it changes nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Meadowlark.Foundation.Web</c> refuses to start outside Development when <c>AllowedHosts</c> is <c>*</c> or
    /// unset, so every service published to Azure needs the name it is reached by. The name is the host of the
    /// service's <c>http</c> endpoint, as Aspire writes it in the container app's Bicep, the same host it gives every
    /// resource that references the endpoint: <c>&lt;app&gt;.&lt;domain&gt;</c> when the endpoint is external, and
    /// <c>&lt;app&gt;.internal.&lt;domain&gt;</c>, the name other apps in the environment use, when it is not.
    /// </para>
    /// <para>
    /// The service is published to Container Apps when it is bound to a Container Apps environment with
    /// <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment. A setting of
    /// <c>AllowedHosts</c> made after this one replaces it.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="otherHosts">
    /// Other names the service is reached by, such as a custom domain, each a single host name:
    /// <c>ReferenceExpression.Create($"{siteHost}")</c> for a parameter, or <c>ReferenceExpression.Create($"orders.example.com")</c>.
    /// </param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">Published to Container Apps, the service has no <c>http</c> endpoint.</exception>
    public static IResourceBuilder<T> WithAzureAllowedHosts<T>(this IResourceBuilder<T> service, params ReferenceExpression[] otherHosts)
        where T : IResourceWithEndpoints, IResourceWithEnvironment
    {
        if (!service.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        // Read as the environment is, once every resource, binding and endpoint is in the model, not as this is called.
        var resources = service.ApplicationBuilder.Resources;
        return service.WithEnvironment(context =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, resources) is not AzureContainerAppEnvironmentResource)
            {
                return;
            }

            if (!service.Resource.Annotations.OfType<EndpointAnnotation>().Any(endpoint => endpoint.Name == EndpointName))
            {
                var names = string.Join(", ", service.Resource.Annotations.OfType<EndpointAnnotation>().Select(endpoint => $"'{endpoint.Name}'"));
                throw new InvalidOperationException(
                    $"'{service.Resource.Name}' has the endpoints [{names}]; expected an '{EndpointName}' endpoint, whose host Azure gives the container app, for WithAzureAllowedHosts.");
            }

            var hosts = new ReferenceExpressionBuilder();
            hosts.Append($"{service.GetEndpoint(EndpointName).Property(EndpointProperty.Host)}");
            foreach (var host in otherHosts)
            {
                hosts.Append($";{host}");
            }

            context.EnvironmentVariables[AllowedHostsVariable] = hosts.Build();
        });
    }
}
