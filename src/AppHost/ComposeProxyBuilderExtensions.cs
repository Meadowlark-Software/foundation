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
    internal const string CaddyTag = "2.11";
    internal const string ServiceEndpoint = "http";
    internal const string UnlessStopped = "unless-stopped";
    internal const string Shell = "sh";

    // Caddy logs each request that it cannot forward. The path can hold a secret, such as a calendar feed's token, and the
    // address is the visitor's. Caddy redacts only the Cookie and Authorization headers itself.
    internal const string LogWithoutVisitors = """
        	log default {
        		format filter {
        			wrap json
        			fields {
        				request>uri delete
        				request>headers delete
        				request>remote_ip delete
        				request>remote_port delete
        				request>client_ip delete
        			}
        		}
        	}
        """;

    // Compose replaces a service's container on each deploy, and Caddy answers 502 at once while there is none. Longer than
    // a service takes to start, and short enough that a visitor to a service that is down still gets an answer.
    internal const string WaitForService = "lb_try_duration 20s";

    // Takes the site's host name and the service's address as its arguments. Caddy's admin API is off, because nothing changes
    // the settings of a running proxy.
    private const string ProxyScript = $$"""
        set -eu
        cat > /tmp/Caddyfile << END
        {
        	admin off
        	persist_config off
        {{LogWithoutVisitors}}
        }

        $1 {
        	reverse_proxy $2 {
        		{{WaitForService}}
        	}
        }
        END
        exec caddy run --config /tmp/Caddyfile --adapter caddyfile
        """;

    private const int DefaultServicePort = 8080;

    // Aspire publishes the dashboard's port without a host port, for which Docker picks a random one on every address.
    private const string DashboardPort = "18888";

    /// <summary>
    /// Adds a Caddy reverse proxy to the Docker Compose environment when the app host publishes. The proxy serves
    /// <paramref name="siteHost"/> over HTTPS and forwards its requests to <paramref name="service"/>, which trusts the
    /// proxy's forwarded headers. When the app host runs, adds nothing.
    /// </summary>
    /// <param name="compose">The Compose environment the proxy is published to.</param>
    /// <param name="name">The name of the proxy's resource and Compose service.</param>
    /// <param name="siteHost">A parameter whose value is the host name the site is served at, such as <c>orders.example.com</c>.</param>
    /// <param name="service">The service the proxy forwards requests to, which calls <c>AddWebDefaults</c>.</param>
    /// <param name="proxyNetwork">
    /// A parameter whose value is the network the proxy reaches the service from, as for
    /// <see cref="PublishBehindComposeProxy(IResourceBuilder{DotnetProjectResource}, IResourceBuilder{ParameterResource})"/>.
    /// </param>
    /// <returns>
    /// The proxy's resource builder, for changing its image tag, <c>2.11</c> by default, or its Compose service. When
    /// the app host runs, the resource is not in the model, so changing it does nothing.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The app host is publishing and <paramref name="service"/> has no <c>http</c> endpoint.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The proxy publishes ports 80 and 443 on the host, so a server holds one. For several sites on a server, use
    /// <c>AddSharedCaddyProxy</c> and <c>AddCaddySite</c>. The proxy redirects HTTP to HTTPS, and gets and renews a
    /// certificate for <paramref name="siteHost"/> from Let's Encrypt. The name's DNS records must point at the host. The
    /// certificate and account are kept in the volume <c>&lt;name&gt;-data</c>. Docker restarts the proxy unless it is
    /// stopped.
    /// </para>
    /// <para>
    /// Publish an <c>A</c> record for the name and no <c>AAAA</c> record. The Compose network has IPv4 addresses only, so
    /// visitors who arrive over IPv6 can all appear to have one address, and then share one rate limit.
    /// </para>
    /// <para>
    /// The proxy's log names the site and the method of a request it could not forward, and never its path, headers, or
    /// visitor's address.
    /// </para>
    /// <para>
    /// The proxy reaches the service's <c>http</c> endpoint over the Compose network at the endpoint's target port,
    /// which is set to <c>8080</c> when the app host sets none. The proxy starts after the service has started, or,
    /// when the service has a healthcheck, such as the one <c>WithHealthProbes</c> adds, after the service is healthy.
    /// </para>
    /// <para>
    /// While the service cannot be reached, such as while a deploy replaces its container, the proxy holds each request and
    /// tries again for up to 20 seconds before it answers 502. A <c>GET</c> request whose connection breaks before the
    /// answer is sent again too, several times a second if it keeps breaking. The service receives any other request once.
    /// </para>
    /// <para>
    /// The service is configured with
    /// <see cref="PublishBehindComposeProxy(IResourceBuilder{DotnetProjectResource}, IResourceBuilder{ParameterResource})"/>.
    /// Published to Compose, it answers for <paramref name="siteHost"/>, unless <c>AllowedHosts</c> is set for it, such as
    /// with <c>WithAllowedHosts</c> to add another name. It takes no port on the host, even if it calls
    /// <c>WithExternalHttpEndpoints</c>, so visitors reach it only through the proxy. The Aspire dashboard takes none
    /// either, unless the app host gives it one with <c>WithHostPort</c>.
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
            // When run, Caddy would request a certificate for a name that does not point at this machine.
            return builder.CreateResourceBuilder(new ContainerResource(name));
        }

        service.PublishBehindComposeProxy(proxyNetwork);
        var endpoint = service.AnswerForSite(name, siteHost);
        service.TakeNoPortOnTheHost();
        compose.ExposeNoUnusedPort(service);
        compose.WaitForHealthy(name, service);
        compose.TakeNoPortForTheDashboard();

        return builder
            .AddContainer(name, CaddyImage, CaddyTag)
            .WithComputeEnvironment(compose)
            .PublishAsDockerComposeService((resource, proxy) =>
            {
                // The last part is the script's own name, so that the command holds its arguments.
                proxy.Entrypoint = [Shell, "-c", ForCompose(ProxyScript), name];
                proxy.Command = [siteHost.AsEnvironmentPlaceholder(resource), $"{service.Resource.Name}:{endpoint.TargetPort}"];
                proxy.Restart = UnlessStopped;
            })
            // Port 80 answers the certificate challenge and redirects everything else to HTTPS.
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

    // Compose reads a single dollar sign as the start of one of its own variables. The scripts must have Unix line endings
    // even when this file is checked out with Windows ones.
    internal static string ForCompose(string script) =>
        script.ReplaceLineEndings("\n").Replace("$", "$$", StringComparison.Ordinal);

    // Returns the endpoint that the proxy forwards requests to.
    internal static EndpointAnnotation AnswerForSite(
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

        // A Compose command is plain text, so the target port must be set before the command is written.
        var endpoint = service.Resource.Annotations.OfType<EndpointAnnotation>().FirstOrDefault(endpoint => endpoint.Name == ServiceEndpoint)
            ?? throw new InvalidOperationException(
                $"'{service.Resource.Name}' has no '{ServiceEndpoint}' endpoint; expected one for the proxy '{proxy}' to forward requests to.");
        endpoint.TargetPort ??= DefaultServicePort;
        return endpoint;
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

    // Whether the service has a healthcheck to wait for is known only once the file is written.
    internal static void WaitForHealthy(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose, string waiting, IResourceBuilder<DotnetProjectResource> service) =>
        compose.ConfigureComposeFile(file =>
        {
            if (file.Services.TryGetValue(service.Resource.Name, out var target) && target.Healthcheck is not null
                && file.Services.TryGetValue(waiting, out var waiter))
            {
                waiter.DependsOn[service.Resource.Name] = new ServiceDependency { Condition = "service_healthy" };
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
