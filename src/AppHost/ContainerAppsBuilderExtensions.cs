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

    /// <summary>
    /// When the app host is published, has the service take the visitor's address and scheme from the headers Container
    /// Apps' ingress forwards, <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c>, from whichever address sends them:
    /// sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and <c>ForwardedHeaders__TrustAnyProxy</c>. Run here, it changes
    /// nothing.
    /// </summary>
    /// <remarks>
    /// The ingress is the only thing that can reach the container, and it has no fixed address, so no proxy can be
    /// listed; without the headers every visitor would seem to be the ingress, and the rate limits would count them all
    /// as one. <c>Meadowlark.Foundation.Web</c> stops the start when ASP.NET reads the headers with no proxy listed,
    /// unless <c>TrustAnyProxy</c> says the ingress is the only way in, so the two are set together. Call it only for a
    /// service that nothing but the ingress reaches: anywhere else, a client could name any address and claim HTTPS.
    /// </remarks>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindContainerAppsIngress(this IResourceBuilder<DotnetProjectResource> service)
    {
        if (!service.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        return service
            .WithEnvironment(AspNetReadsHeadersVariable, "true")
            .WithEnvironment(TrustAnyProxyVariable, "true");
    }

    /// <summary>
    /// When the app host is published, has the service take the visitor's address and scheme from the headers Container
    /// Apps' ingress forwards, only when they come from <paramref name="ingressNetwork"/>: sets
    /// <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and <c>ForwardedHeaders__KnownNetworks__0</c>. Run here, it changes
    /// nothing.
    /// </summary>
    /// <remarks>
    /// For a service that something besides the ingress can reach, such as another container in the same virtual
    /// network, where trusting any sender would let it name any address. Azure does not document the ingress's range;
    /// it is the one a deployed service sees requests come from.
    /// </remarks>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="ingressNetwork">The network the ingress reaches the container from, such as <c>100.100.0.0/16</c>.</param>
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

        if (!service.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        return service
            .WithEnvironment(AspNetReadsHeadersVariable, "true")
            .WithEnvironment(KnownNetworkVariable, ingressNetwork);
    }
}
