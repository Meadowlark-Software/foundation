using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

/// <summary>What a service published to Docker Compose behind a reverse proxy needs from the app host.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class ComposeProxyBuilderExtensions
{
    internal const string AspNetReadsHeadersVariable = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
    internal const string KnownNetworkVariable = "ForwardedHeaders__KnownNetworks__0";

    /// <summary>
    /// <c>172.16.0.0/12</c>, the private range Docker gives its Compose networks addresses from; Podman's are in
    /// <c>10.89.0.0/16</c>.
    /// </summary>
    public const string DockerNetworks = "172.16.0.0/12";

    /// <summary>
    /// When the service is published to Docker Compose, has it take the visitor's address and scheme from the headers a
    /// proxy beside it forwards, such as Caddy's, only when they come from <paramref name="proxyNetwork"/>: sets
    /// <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and the first of the known networks,
    /// <c>ForwardedHeaders__KnownNetworks__0</c>, so a network the service lists itself goes at another index. Run
    /// here, or published anywhere else, it changes nothing.
    /// </summary>
    /// <remarks>
    /// Without the headers every visitor would seem to be the proxy, and the rate limits would count them all as one.
    /// The service is published to Compose when it is bound to a Compose environment with <c>WithComputeEnvironment</c>,
    /// or when that environment is the app host's only compute environment.
    /// </remarks>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="proxyNetwork">
    /// The network the proxy reaches the service from, usually <see cref="DockerNetworks"/>, or a parameter whose value
    /// it is, such as <c>builder.AddParameter("proxy-network", ComposeProxyBuilderExtensions.DockerNetworks, publishValueAsDefault: true)</c>,
    /// for a server that runs Podman to change.
    /// </param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindComposeProxy(
        this IResourceBuilder<DotnetProjectResource> service, IResourceBuilder<ParameterResource> proxyNetwork) =>
        service.WithProxyEnvironment(ReferenceExpression.Create($"{proxyNetwork}"));

    /// <summary>
    /// As <see cref="PublishBehindComposeProxy(IResourceBuilder{DotnetProjectResource}, IResourceBuilder{ParameterResource})"/>,
    /// with the network fixed, such as <see cref="DockerNetworks"/>.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="proxyNetwork">The network the proxy reaches the service from, usually <see cref="DockerNetworks"/>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="proxyNetwork"/> is not a network such as <c>172.16.0.0/12</c>.</exception>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindComposeProxy(
        this IResourceBuilder<DotnetProjectResource> service, string proxyNetwork)
    {
        // Checked in either mode, so a mistake shows on the first run, not on the first deploy.
        if (!System.Net.IPNetwork.TryParse(proxyNetwork, out _))
        {
            throw new ArgumentException(
                $"The proxy's network is '{proxyNetwork}'; expected a network such as '{DockerNetworks}'.", nameof(proxyNetwork));
        }

        return service.WithProxyEnvironment(ReferenceExpression.Create($"{proxyNetwork}"));
    }

    // Decided as the environment is read, once every resource and binding is in the model, not as this is called.
    private static IResourceBuilder<DotnetProjectResource> WithProxyEnvironment(
        this IResourceBuilder<DotnetProjectResource> service, ReferenceExpression proxyNetwork)
    {
        var resources = service.ApplicationBuilder.Resources;
        return service.WithEnvironment(context =>
        {
            if (context.ExecutionContext.IsPublishMode && PublishTarget.EnvironmentOf(service.Resource, resources) is DockerComposeEnvironmentResource)
            {
                context.EnvironmentVariables[AspNetReadsHeadersVariable] = "true";
                context.EnvironmentVariables[KnownNetworkVariable] = proxyNetwork;
            }
        });
    }
}
