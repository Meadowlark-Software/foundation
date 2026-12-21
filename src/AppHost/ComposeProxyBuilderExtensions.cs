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

    internal const string CaddyImage = "caddy";
    internal const string CaddyTag = "2.10";
    internal const string ServiceEndpoint = "http";
    internal const string UnlessStopped = "unless-stopped";
    private const int DefaultServicePort = 8080;

    /// <summary>
    /// Adds Caddy, when the app host publishes, as a Docker Compose service that serves <paramref name="siteHost"/> over
    /// HTTPS and passes its requests to <paramref name="service"/>, and has the service trust the proxy's forwarded
    /// headers. Otherwise, adds nothing.
    /// </summary>
    /// <param name="compose">The Compose environment the proxy is published to.</param>
    /// <param name="name">The name of the proxy's resource and Compose service.</param>
    /// <param name="siteHost">A parameter whose value is the host name the site is served at, such as <c>orders.example.com</c>.</param>
    /// <param name="service">The service the proxy passes requests to, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="proxyNetwork">
    /// A parameter whose value is the network the proxy reaches the service from, as for
    /// <see cref="PublishBehindComposeProxy(IResourceBuilder{DotnetProjectResource}, IResourceBuilder{ParameterResource})"/>.
    /// </param>
    /// <returns>
    /// The proxy's resource builder, to change its image tag, <c>2.10</c> by default, or Compose service. When the app host runs, the resource is not
    /// in the model, so changing it does nothing.
    /// </returns>
    /// <remarks>
    /// <para>
    /// The proxy publishes ports 80 and 443 on the host, gets and renews a certificate for <paramref name="siteHost"/> from
    /// Let's Encrypt, which needs the name's DNS records to point at the host, and redirects HTTP to HTTPS. Its certificate
    /// and account are kept in the volume <c>&lt;name&gt;-data</c>, so a restart does not ask for a new one. It is
    /// restarted unless stopped.
    /// </para>
    /// <para>
    /// The proxy reaches the service's <c>http</c> endpoint over the Compose network, on its port in the container, which is
    /// set to <c>8080</c> when the app host sets none. It starts once the service has started, or once it is healthy when
    /// the service has a healthcheck, such as the one <c>WithHealthProbes</c> gives it.
    /// </para>
    /// <para>
    /// The service is configured with
    /// <see cref="PublishBehindComposeProxy(IResourceBuilder{DotnetProjectResource}, IResourceBuilder{ParameterResource})"/>.
    /// Its <c>AllowedHosts</c> is left to the app host, which passes <paramref name="siteHost"/> to <c>WithAllowedHosts</c>.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<ContainerResource> AddCaddyProxy(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose,
        [ResourceName] string name,
        IResourceBuilder<ParameterResource> siteHost,
        IResourceBuilder<DotnetProjectResource> service,
        IResourceBuilder<ParameterResource> proxyNetwork)
    {
        var builder = compose.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            // Run here, Caddy would ask Let's Encrypt for a name that does not point at this machine.
            return builder.CreateResourceBuilder(new ContainerResource(name));
        }

        service.PublishBehindComposeProxy(proxyNetwork);

        // The Compose file takes only text for a command, so the service's port is fixed here, where the command can read it.
        var endpoint = service.Resource.Annotations.OfType<EndpointAnnotation>().FirstOrDefault(endpoint => endpoint.Name == ServiceEndpoint)
            ?? throw new InvalidOperationException(
                $"'{service.Resource.Name}' has no '{ServiceEndpoint}' endpoint; expected one for the proxy '{name}' to pass requests to.");
        endpoint.TargetPort ??= DefaultServicePort;

        // The proxy waits for the service to be healthy only when the service has a healthcheck to pass, which is known
        // only once the file is written.
        compose.ConfigureComposeFile(file =>
        {
            if (file.Services.TryGetValue(service.Resource.Name, out var target) && target.Healthcheck is not null
                && file.Services.TryGetValue(name, out var proxy))
            {
                proxy.DependsOn[service.Resource.Name] = new ServiceDependency { Condition = "service_healthy" };
            }
        });

        return builder
            .AddContainer(name, CaddyImage, CaddyTag)
            .WithComputeEnvironment(compose)
            .PublishAsDockerComposeService((resource, proxy) =>
            {
                // The site's name goes in as the Compose file's placeholder for the parameter.
                proxy.Command =
                [
                    "caddy", "reverse-proxy",
                    "--from", siteHost.AsEnvironmentPlaceholder(resource),
                    "--to", $"{service.Resource.Name}:{endpoint.TargetPort}",
                ];
                proxy.Restart = UnlessStopped;
            })
            // 80 answers the certificate's challenge and redirects everything else to HTTPS.
            .WithEndpoint(port: 80, targetPort: 80, scheme: "tcp", name: "http", isExternal: true)
            .WithEndpoint(port: 443, targetPort: 443, scheme: "tcp", name: "https", isExternal: true)
            .WithVolume($"{name}-data", "/data")
            .WaitFor(service);
    }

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
