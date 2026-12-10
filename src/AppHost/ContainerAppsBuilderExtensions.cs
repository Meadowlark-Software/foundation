using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

/// <summary>What a service published to Azure Container Apps needs from the app host.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ContainerAppsBuilderExtensions
{
    internal const string AspNetReadsHeadersVariable = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
    internal const string TrustAnyProxyVariable = "ForwardedHeaders__TrustAnyProxy";
    internal const string KnownNetworkVariable = "ForwardedHeaders__KnownNetworks__0";

    // Named, not referenced, so an app host that never publishes to Azure does not take Azure's packages; the tests
    // publish to a real Container Apps environment, so a rename in Aspire fails them rather than turning this off.
    private const string ContainerAppsEnvironmentType = "Aspire.Hosting.Azure.AppContainers.AzureContainerAppEnvironmentResource";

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
    /// Whether <paramref name="resource"/> is published to a Container Apps environment: the one it is bound to, or the
    /// app host's only compute environment, as Aspire assigns it.
    /// </summary>
    internal static bool IsPublishedToContainerApps(IResource resource, IEnumerable<IResource> resources)
    {
        for (var type = PublishTarget.EnvironmentOf(resource, resources)?.GetType(); type is not null; type = type.BaseType)
        {
            if (type.FullName == ContainerAppsEnvironmentType)
            {
                return true;
            }
        }

        return false;
    }

    // Decided as the environment is read, once every resource and binding is in the model, not as this is called.
    private static IResourceBuilder<DotnetProjectResource> WithIngressEnvironment(
        this IResourceBuilder<DotnetProjectResource> service, string proxyVariable, string proxyValue)
    {
        var resources = service.ApplicationBuilder.Resources;
        return service.WithEnvironment(context =>
        {
            if (context.ExecutionContext.IsPublishMode && IsPublishedToContainerApps(service.Resource, resources))
            {
                context.EnvironmentVariables[AspNetReadsHeadersVariable] = "true";
                context.EnvironmentVariables[proxyVariable] = proxyValue;
            }
        });
    }
}
