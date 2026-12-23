using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure.AppContainers;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides extension methods that set the host names a service published to Azure Container Apps answers for.</summary>
public static class AzureAllowedHostsBuilderExtensions
{
    internal const string AllowedHostsVariable = "AllowedHosts";

    /// <summary>The endpoint that Aspire publishes as the container app's ingress, whose host Azure assigns.</summary>
    internal const string EndpointName = "http";

    /// <summary>
    /// Sets <c>AllowedHosts</c> to the host name Azure gives the service's container app, followed by
    /// <paramref name="otherHosts"/> and the names given to <c>WithCustomDomain</c>, separated by <c>;</c>, when the service
    /// is published to Azure Container Apps. Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="otherHosts">
    /// Other host names the service is reached by, such as one that another proxy serves, each a single name, such as
    /// <c>ReferenceExpression.Create($"{siteHost}")</c> for a parameter or <c>ReferenceExpression.Create($"orders.example.com")</c>.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">The service is published to Container Apps and has no <c>http</c> endpoint.</exception>
    /// <remarks>
    /// <para>
    /// <c>Meadowlark.Foundation.Web</c> refuses to start outside Development when <c>AllowedHosts</c> is <c>*</c>,
    /// <c>0.0.0.0</c>, or <c>[::]</c>, or is unset. The host name is the host of the service's <c>http</c> endpoint:
    /// <c>&lt;app&gt;.&lt;domain&gt;</c> when the endpoint is external, and <c>&lt;app&gt;.internal.&lt;domain&gt;</c>
    /// when it is not.
    /// </para>
    /// <para>
    /// A service is published to Container Apps when it is bound to a Container Apps environment with
    /// <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment. A later setting
    /// of <c>AllowedHosts</c> replaces this one.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> WithAzureAllowedHosts<T>(this IResourceBuilder<T> service, params ReferenceExpression[] otherHosts)
        where T : IResourceWithEndpoints, IResourceWithEnvironment
    {
        if (!service.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        // Decided when the environment is read, because resources, bindings, and endpoints can be added after this
        // call.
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
                    $"'{service.Resource.Name}' has the endpoints [{names}]; expected an '{EndpointName}' endpoint for WithAzureAllowedHosts.");
            }

            var hosts = new ReferenceExpressionBuilder();
            hosts.Append($"{service.GetEndpoint(EndpointName).Property(EndpointProperty.Host)}");
            foreach (var host in otherHosts)
            {
                hosts.Append($";{host}");
            }

            var given = otherHosts.Select(host => host.ValueExpression).ToHashSet(StringComparer.Ordinal);
            foreach (var domain in service.Resource.Annotations.OfType<CustomDomainAnnotation>().Where(domain => given.Add(domain.Host.ValueExpression)))
            {
                hosts.Append($";{domain.Host}");
            }

            context.EnvironmentVariables[AllowedHostsVariable] = hosts.Build();
        });
    }
}
