using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.Docker.Resources.ComposeNodes;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods for a service published to Docker Compose behind a reverse proxy.</summary>
public static class ComposeProxyBuilderExtensions
{
    internal const string AspNetReadsHeadersVariable = "ASPNETCORE_FORWARDEDHEADERS_ENABLED";
    internal const string KnownNetworkVariable = "ForwardedHeaders__KnownNetworks__0";

    /// <summary>
    /// Represents <c>172.16.0.0/12</c>, the private range Docker assigns Compose network addresses from.
    /// </summary>
    /// <remarks>Podman assigns addresses from <c>10.89.0.0/16</c>.</remarks>
    public const string DockerNetworks = "172.16.0.0/12";

    internal const string ServiceEndpoint = "http";
    internal const string UnlessStopped = "unless-stopped";

    private const int DefaultServicePort = 8080;

    // Aspire publishes the dashboard's port without a host port, for which Docker picks a random one on every address.
    private const string DashboardPort = "18888";

    /// <summary>
    /// Configures the service, when it is published to Docker Compose, to take the visitor's address and scheme from the
    /// forwarded headers of a proxy in <paramref name="proxyNetwork"/>. Otherwise, does nothing.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="proxyNetwork">
    /// A parameter whose value is the network the proxy reaches the service from, such as
    /// <c>builder.AddParameter("proxy-network", ComposeProxyBuilderExtensions.DockerNetworks, publishValueAsDefault: true)</c>,
    /// so a server that runs Podman can change it.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Sets <c>ASPNETCORE_FORWARDEDHEADERS_ENABLED</c> and <c>ForwardedHeaders__KnownNetworks__0</c>, so a network the
    /// service lists itself must use another index. Without the headers, every visitor appears to be the proxy, and rate
    /// limits count them all as one.
    /// </para>
    /// <para>
    /// A service is published to Compose when it is bound to a Compose environment with <c>WithComputeEnvironment</c>, or
    /// when that environment is the app host's only compute environment.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DotnetProjectResource> PublishBehindComposeProxy(
        this IResourceBuilder<DotnetProjectResource> service, IResourceBuilder<ParameterResource> proxyNetwork) =>
        service.WithProxyEnvironment(ReferenceExpression.Create($"{proxyNetwork}"));

    /// <summary>
    /// Configures the service, when it is published to Docker Compose, to take the visitor's address and scheme from the
    /// forwarded headers of a proxy in a fixed network. Otherwise, does nothing.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="proxyNetwork">The network the proxy reaches the service from, usually <see cref="DockerNetworks"/>.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentException"><paramref name="proxyNetwork"/> is not a network such as <c>172.16.0.0/12</c>.</exception>
    /// <remarks>
    /// See <see cref="PublishBehindComposeProxy(IResourceBuilder{DotnetProjectResource}, IResourceBuilder{ParameterResource})"/>.
    /// The network is checked whether the app host runs or publishes.
    /// </remarks>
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

    internal static void AnswerForSite(
        this IResourceBuilder<DotnetProjectResource> service, string proxy, IResourceBuilder<ParameterResource> siteHost)
    {
        var resources = service.ApplicationBuilder.Resources;
        service.WithEnvironment(context =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, resources) is DockerComposeEnvironmentResource)
            {
                context.EnvironmentVariables.TryAdd(AllowedHostsBuilderExtensions.AllowedHostsVariable, ReferenceExpression.Create($"{siteHost}"));
            }
        });

        var endpoint = service.Resource.Annotations.OfType<EndpointAnnotation>().FirstOrDefault(endpoint => endpoint.Name == ServiceEndpoint)
            ?? throw new InvalidOperationException(
                $"'{service.Resource.Name}' has no '{ServiceEndpoint}' endpoint; expected one for the proxy '{proxy}' to forward requests to.");
        endpoint.TargetPort ??= DefaultServicePort;
    }

    // Compose publishes an external endpoint on a port of the host, which Docker opens past the host's firewall. Decided
    // when the app starts, because endpoints and bindings can be changed after this call. A port that the app host adds to
    // the Compose service itself is kept.
    internal static void TakeNoPortOnTheHost(this IResourceBuilder<DotnetProjectResource> service) =>
        service.ApplicationBuilder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                foreach (var endpoint in service.Resource.Annotations.OfType<EndpointAnnotation>())
                {
                    endpoint.IsExternal = false;
                }
            }

            return Task.CompletedTask;
        });

    // Aspire exposes an endpoint that has no target port, such as the https one of a launch profile, at a port that is a
    // setting, such as ${ORDERS_API_PORT}. Nothing listens there, and the server would have to give it a value.
    internal static void ExposeNoUnusedPort(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose, IResourceBuilder<DotnetProjectResource> service) =>
        compose.ConfigureComposeFile(file =>
        {
            if (file.Services.TryGetValue(service.Resource.Name, out var target))
            {
                target.Expose.RemoveAll(port => port.StartsWith("${", StringComparison.Ordinal));
            }
        });

    internal static void TakeNoPortForTheDashboard(this IResourceBuilder<DockerComposeEnvironmentResource> compose) =>
        compose.ConfigureComposeFile(file =>
        {
            if (file.Services.TryGetValue($"{compose.Resource.Name}-dashboard", out var dashboard) && dashboard.Ports.Remove(DashboardPort))
            {
                dashboard.Expose.Add(DashboardPort);
            }
        });

    // Decided when the environment is read, because resources and bindings can be added after this call.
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
