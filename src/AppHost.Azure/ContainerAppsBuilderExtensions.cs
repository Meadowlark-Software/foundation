using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>What a service published to Azure Container Apps needs from the app host.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ContainerAppsBuilderExtensions
{
    internal const string AspNetReadsHeadersVariable = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
    internal const string TrustAnyProxyVariable = "ForwardedHeaders__TrustAnyProxy";
    internal const string KnownNetworkVariable = "ForwardedHeaders__KnownNetworks__0";

    /// <summary>
    /// <c>100.100.0.0/16</c>, the network Azure Container Apps' ingress reaches a container from in the environments
    /// Aspire makes, which have workload profiles: pass it to
    /// <see cref="PublishBehindContainerAppsIngress(IResourceBuilder{DotnetProjectResource}, string)"/>.
    /// </summary>
    /// <remarks>
    /// Azure does not document where the ingress's requests come from. It reserves <c>100.100.0.0/17</c> and three
    /// <c>/19</c>s after it, all within this network, for an environment's own infrastructure, so no subnet of the
    /// app's can overlap it, and a deployed service in an environment joined to a virtual network has seen its ingress
    /// there. Where the ingress comes from elsewhere, a service that trusts only this network sees every visitor as the
    /// ingress and every request as plain HTTP, so check the address requests come from after the first deploy.
    /// </remarks>
    public const string IngressNetwork = "100.100.0.0/16";

    /// <summary>
    /// When the service is published to an Azure Container Apps environment, has it take the visitor's address and
    /// scheme from the headers the environment's ingress forwards, <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c>,
    /// from whichever address sends them: sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and
    /// <c>ForwardedHeaders__TrustAnyProxy</c>. Run here, or published anywhere else, such as to Docker Compose or
    /// Kubernetes, it changes nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The ingress has no fixed address, so no proxy can be listed; without the headers every visitor would seem to be
    /// the ingress, and the rate limits would count them all as one. Aspire sets
    /// <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> on each published project with an endpoint, unless
    /// <c>DisableForwardedHeaders()</c> says not to, and <c>Meadowlark.Foundation.Web</c> stops the start when it is set
    /// with no proxy listed unless <c>TrustAnyProxy</c> is set, so the two are set together.
    /// </para>
    /// <para>
    /// Trusting any sender is safe only where the ingress is the only thing that can reach the container. In an
    /// environment joined to a virtual network, or with other apps beside it that call the service directly, anything
    /// that reaches the container could name any address and claim HTTPS: use the overload that takes the ingress's
    /// network there.
    /// </para>
    /// <para>
    /// The service is published to Container Apps when it is bound to a Container Apps environment with
    /// <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment.
    /// </para>
    /// </remarks>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindContainerAppsIngress(this IResourceBuilder<DotnetProjectResource> service) =>
        service.WithIngressEnvironment(TrustAnyProxyVariable, "true");

    /// <summary>
    /// When the service is published to an Azure Container Apps environment, has it take the visitor's address and
    /// scheme from the headers the environment's ingress forwards, only when they come from
    /// <paramref name="ingressNetwork"/>: sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and the first of the known
    /// networks, <c>ForwardedHeaders__KnownNetworks__0</c>, so a network the service lists itself goes at another index.
    /// Run here, or published anywhere else, it changes nothing.
    /// </summary>
    /// <remarks>
    /// For an environment where something besides the ingress can reach the container, such as one joined to a virtual
    /// network, where trusting any sender would let it name any address. Azure does not document the ingress's range;
    /// <see cref="IngressNetwork"/> is the one deployed services see requests come from. The service counts as published
    /// to Container Apps as for <see cref="PublishBehindContainerAppsIngress(IResourceBuilder{DotnetProjectResource})"/>.
    /// </remarks>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="ingressNetwork">The network the ingress reaches the container from, usually <see cref="IngressNetwork"/>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="ingressNetwork"/> is not a network such as <c>100.100.0.0/16</c>.</exception>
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
    /// When the service is published to an Azure Container Apps environment, runs it as one replica, never more, and,
    /// with <paramref name="stopWhenIdle"/>, none while no request is under way, so the first request after a quiet spell
    /// waits for it to start. Run here, or published anywhere else, it changes nothing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Left to Azure, a container app adds a replica for every ten requests under way, up to ten, so a flood from anyone
    /// is paid for ten times over; and each replica keeps its own rate-limit counts and runs every scheduled job, so ten
    /// replicas let ten times as many requests through. One replica suits an app used by few people; a service that must
    /// stay up through a replica's restart sets its own scale with <c>PublishAsAzureContainerApp</c> instead.
    /// </para>
    /// <para>
    /// The scale is set beside any other customization of the container app, such as a custom domain. A deploy still runs
    /// the new revision's replica beside the old one's for a minute or two. The service is published to Container Apps as
    /// for <see cref="PublishBehindContainerAppsIngress(IResourceBuilder{DotnetProjectResource})"/>.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which is not a Container Apps job.</param>
    /// <param name="stopWhenIdle">Whether to run no replica while no request is under way.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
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
