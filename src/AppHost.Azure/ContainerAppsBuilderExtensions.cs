using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides extension methods for a service published to Azure Container Apps.</summary>
public static class ContainerAppsBuilderExtensions
{
    internal const string AspNetReadsHeadersVariable = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
    internal const string TrustAnyProxyVariable = "ForwardedHeaders__TrustAnyProxy";
    internal const string KnownNetworkVariable = "ForwardedHeaders__KnownNetworks__0";

    /// <summary>
    /// Represents <c>100.100.0.0/16</c>, the network from which the Azure Container Apps ingress reaches a container in the
    /// workload-profile environments Aspire creates. Pass it to <see cref="PublishBehindContainerAppsIngress"/>.
    /// </summary>
    /// <remarks>
    /// Azure does not document where the ingress's requests come from; this network contains the ranges Azure reserves for
    /// an environment's infrastructure. If the ingress uses another address, a service that trusts only this network sees
    /// every visitor as the ingress and every request as plain HTTP, so check the address requests come from after the
    /// first deployment.
    /// </remarks>
    public const string IngressNetwork = "100.100.0.0/16";

    /// <summary>
    /// Configures the service, when it is published to Azure Container Apps, to take the visitor's address and scheme from
    /// the <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> headers, from any sender. Otherwise, does nothing.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and <c>ForwardedHeaders__TrustAnyProxy</c>. The ingress has no fixed
    /// address, so no proxy can be listed; without the headers, every visitor appears to be the ingress, and rate limits
    /// count them all as one. Both are needed: Aspire sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> unless
    /// <c>DisableForwardedHeaders()</c> is called, and <c>Meadowlark.Foundation.Web</c> fails to start when it is set
    /// with no proxy listed and <c>TrustAnyProxy</c> unset.
    /// </para>
    /// <para>
    /// Trusting any sender is safe only when the ingress is the only thing that can reach the container. In an environment
    /// joined to a virtual network, or with other apps that call the service directly, a caller could claim any address
    /// and HTTPS: use <see cref="PublishBehindContainerAppsIngress"/> there.
    /// </para>
    /// <para>
    /// A service is published to Container Apps when it is bound to a Container Apps environment with
    /// <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindContainerAppsIngressTrustingAnyProxy(this IResourceBuilder<DotnetProjectResource> service) =>
        service.WithIngressEnvironment(TrustAnyProxyVariable, "true");

    /// <summary>
    /// Configures the service, when it is published to Azure Container Apps, to take the visitor's address and scheme from
    /// the ingress's forwarded headers only when they come from <paramref name="ingressNetwork"/>. Otherwise, does nothing.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="ingressNetwork">The network the ingress reaches the container from, usually <see cref="IngressNetwork"/>.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="ingressNetwork"/> is not a network such as <c>100.100.0.0/16</c>.</exception>
    /// <remarks>
    /// Use it for an environment where something besides the ingress can reach the container, such as one joined to a
    /// virtual network. Sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and <c>ForwardedHeaders__KnownNetworks__0</c>, so a
    /// network the service lists itself must use another index. The network is checked whether the app host runs or
    /// publishes.
    /// </remarks>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindContainerAppsIngress(
        this IResourceBuilder<DotnetProjectResource> service, string ingressNetwork)
    {
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        if (!System.Net.IPNetwork.TryParse(ingressNetwork, out _))
        {
            throw new ArgumentException(
                $"The ingress's network is '{ingressNetwork}'; expected a network such as '100.100.0.0/16'.", nameof(ingressNetwork));
        }

        return service.WithIngressEnvironment(KnownNetworkVariable, ingressNetwork);
    }

    /// <summary>
    /// Limits the service to one replica when it is published to Azure Container Apps, and optionally to none while it is
    /// idle. Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which is not a Container Apps job.</param>
    /// <param name="stopWhenIdle">
    /// <see langword="true"/> to run no replica while no request is in progress, so the first request after an idle period
    /// waits for the service to start; otherwise, <see langword="false"/>. The default is <see langword="false"/>.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// By default, a container app adds a replica for every ten concurrent requests, up to ten, so a flood of requests costs
    /// up to ten times as much; and each replica keeps its own rate-limit counts and runs every scheduled job. One replica
    /// suits an app with few users; a service that must stay up through a replica's restart sets its own scale with
    /// <c>PublishAsAzureContainerApp</c> instead.
    /// </para>
    /// <para>
    /// The scale is applied alongside any other customization of the container app, such as a custom domain. A deployment
    /// still runs the new revision's replica beside the old one for a minute or two.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> PublishAsOneContainerAppReplica<T>(this IResourceBuilder<T> service, bool stopWhenIdle = false)
        where T : IComputeResource
    {
        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        // Decided as the app starts, once the service's environment is known: a Container Apps customization on a service
        // published elsewhere would be misread.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is AzureContainerAppEnvironmentResource)
            {
                service.WithAnnotation(new AzureContainerAppCustomizationAnnotation((_, app) =>
                {
                    app.Template.Scale.MinReplicas = stopWhenIdle ? 0 : 1;
                    app.Template.Scale.MaxReplicas = 1;
                }));
            }

            return Task.CompletedTask;
        });
        return service;
    }

    // Decided as the environment is read, once every resource and binding is in the model, not as this is called.
    private static IResourceBuilder<DotnetProjectResource> WithIngressEnvironment(
        this IResourceBuilder<DotnetProjectResource> service, string proxyVariable, string proxyValue)
    {
        var resources = service.ApplicationBuilder.Resources;
        return service.WithEnvironment(context =>
        {
            if (context.ExecutionContext.IsPublishMode && PublishTarget.EnvironmentOf(service.Resource, resources) is AzureContainerAppEnvironmentResource)
            {
                context.EnvironmentVariables[AspNetReadsHeadersVariable] = "true";
                context.EnvironmentVariables[proxyVariable] = proxyValue;
            }
        });
    }
}
