using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ComposeNodes;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>
/// Provides extension methods for several sites on one server, each published to a Docker Compose file of its own, that
/// share one reverse proxy.
/// </summary>
public static class ComposeSharedProxyBuilderExtensions
{
    // Aspire's Compose types cannot name a network or a volume, and Compose puts the project's name before the name in the
    // file. The proxy's file therefore sets its project's name, which makes the names that the sites' files use certain.
    internal const string Project = "caddy";
    internal const string Sites = "sites";
    internal const string SharedSites = $"{Project}_{Sites}";

    // Outside the ranges that Docker assigns networks from, so no other network has it already.
    internal const string SitesNetwork = "10.199.80.0/24";

    private const string SitesFolder = "/sites";

    // Caddy logs each request that it cannot forward. The path can hold a secret, such as a calendar feed's token, and the
    // address is the visitor's. Caddy redacts only the Cookie and Authorization headers itself.
    private const string LogWithoutVisitors = """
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

    // Written on each start, so the proxy's version decides it. Whoever controls the admin socket can read every site's
    // certificate, so only the proxy's own container may mount the volume.
    private const string ProxyScript = $$"""
        set -eu
        cat > /sites/Caddyfile << 'END'
        {
        	admin unix//sites/admin.sock
        {{LogWithoutVisitors}}
        }

        import *.caddy
        END
        exec caddy run --config /sites/Caddyfile --adapter caddyfile
        """;

    /// <summary>
    /// Adds a Caddy reverse proxy that serves every site on the server to the Docker Compose environment when the app host
    /// publishes. When the app host runs, adds nothing.
    /// </summary>
    /// <param name="compose">The Compose environment the proxy is published to, which holds no site.</param>
    /// <param name="name">The name of the proxy's resource and Compose service.</param>
    /// <returns>
    /// The proxy's resource builder, for changing its image tag, <c>2.11</c> by default, or its Compose service. When
    /// the app host runs, the resource is not in the model, so changing it does nothing.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Publish the proxy from an app host of its own, and start it before the first site. It serves each <c>*.caddy</c>
    /// file in its folder <c>/sites</c>, which the server adds for each site, as the package's README says. Its Compose
    /// file creates the network that the sites use, <c>caddy_sites</c>, so a server holds one shared proxy. The name comes
    /// from the Compose project's, which the file sets to <c>caddy</c>: started with another, such as with
    /// <c>--project-name</c>, no site finds the proxy.
    /// </para>
    /// <para>
    /// The folder is a volume, also named <c>caddy_sites</c>, and holds the socket of Caddy's admin API. Let no site mount
    /// it: whoever can reach the socket can read every site's certificate and take every site's visitors.
    /// </para>
    /// <para>
    /// The proxy publishes ports 80 and 443 on the host, redirects HTTP to HTTPS, and gets and renews a certificate for
    /// each site from Let's Encrypt. The certificates and account are kept in the volume <c>&lt;name&gt;-data</c>. Docker
    /// restarts the proxy unless it is stopped, and it then serves the same sites. An update of the proxy interrupts them
    /// all while it restarts.
    /// </para>
    /// <para>
    /// The proxy's log names the site and the method of a request it could not forward, and never its path, headers, or
    /// visitor's address.
    /// </para>
    /// <para>
    /// The Aspire dashboard takes no port on the host, unless the app host gives it one with <c>WithHostPort</c>.
    /// </para>
    /// <para>The network's range is <c>10.199.80.0/24</c>. Docker refuses to create it if the server uses the range.</para>
    /// </remarks>
    public static IResourceBuilder<ContainerResource> AddSharedCaddyProxy(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose, [ResourceName] string name)
    {
        var builder = compose.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return builder.CreateResourceBuilder(new ContainerResource(name));
        }

        compose.TakeNoPortForTheDashboard();
        compose.ConfigureComposeFile(file =>
        {
            file.Name = Project;
            file.Networks[Sites] = new Network
            {
                Name = Sites,
                Driver = "bridge",
                Ipam = new Ipam { Config = { new Dictionary<string, string>(StringComparer.Ordinal) { ["subnet"] = SitesNetwork } } },
            };
            file.Volumes[Sites] = new Volume { Name = Sites, Driver = "local" };
        });

        return builder
            .AddContainer(name, "caddy", "2.11")
            .WithComputeEnvironment(compose)
            .PublishAsDockerComposeService((_, proxy) =>
            {
                proxy.Entrypoint = ["sh", "-c", ForCompose(ProxyScript)];
                proxy.Networks = [Sites];
                proxy.Restart = ComposeProxyBuilderExtensions.UnlessStopped;
            })
            // Port 80 answers the certificate challenge and redirects everything else to HTTPS.
            .WithEndpoint(port: 80, targetPort: 80, scheme: "tcp", name: "http", isExternal: true)
            .WithEndpoint(port: 443, targetPort: 443, scheme: "tcp", name: "https", isExternal: true)
            .WithVolume($"{name}-data", "/data")
            .WithVolume(Sites, SitesFolder);
    }

    /// <summary>
    /// Configures <paramref name="service"/> to be reached through the server's shared Caddy proxy, whose forwarded headers
    /// it trusts, and to answer for <paramref name="siteHost"/>, when the app host publishes to Docker Compose. When the
    /// app host runs, does nothing.
    /// </summary>
    /// <param name="compose">The Compose environment the service is published to.</param>
    /// <param name="siteHost">A parameter whose value is the host name the site is served at, such as <c>orders.example.com</c>.</param>
    /// <param name="service">The service the proxy forwards requests to, which calls <c>AddWebDefaults</c>.</param>
    /// <returns>The Compose environment's resource builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The app host is publishing and <paramref name="service"/> has no <c>http</c> endpoint.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The proxy that <c>AddSharedCaddyProxy</c> adds must be running on the server. The Compose file does not change the
    /// proxy, because what can change it can also read every site's certificate and take every site's visitors. Whoever
    /// looks after the server adds the site to the proxy there, as the package's README says. The proxy reaches the one
    /// service that joins the network <c>caddy_sites</c> by its container's name, at the port in its <c>HTTP_PORTS</c>.
    /// </para>
    /// <para>
    /// The service, and nothing else in the Compose file, joins the network <c>caddy_sites</c>, where the other sites'
    /// services can reach it too. It trusts the forwarded headers of that network only, so another site's service can claim
    /// any visitor's address to it, but cannot sign in as anyone. Put only sites that you trust on one server. Its container gets the service's
    /// name, unless the app host sets another. Docker refuses to start two containers with one name, so two sites on a
    /// server cannot both name their service <c>api</c>.
    /// </para>
    /// <para>
    /// Publish an <c>A</c> record for the site and no <c>AAAA</c> record. The network has IPv4 addresses only, so visitors who
    /// arrive over IPv6 can all appear to have one address, and then share one rate limit.
    /// </para>
    /// <para>
    /// The service's <c>http</c> endpoint gets the target port <c>8080</c> when the app host sets none. The service answers
    /// for <paramref name="siteHost"/>, unless <c>AllowedHosts</c> is set for it, such as with <c>WithAllowedHosts</c>. It takes
    /// no port on the host, even if it calls <c>WithExternalHttpEndpoints</c>. The Aspire dashboard takes none either, unless
    /// the app host gives it one with <c>WithHostPort</c>.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DockerComposeEnvironmentResource> AddCaddySite(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose,
        IResourceBuilder<ParameterResource> siteHost,
        IResourceBuilder<DotnetProjectResource> service)
    {
        if (!compose.ApplicationBuilder.ExecutionContext.IsPublishMode)
        {
            return compose;
        }

        service.PublishBehindComposeProxy(SitesNetwork);
        service.AnswerForSite(Project, siteHost);
        service.TakeNoPortOnTheHost();
        compose.ExposeNoUnusedPort(service);
        compose.TakeNoPortForTheDashboard();
        return compose.ConfigureComposeFile(file =>
        {
            file.Networks[SharedSites] = new Network { Name = SharedSites, External = true };
            if (file.Services.TryGetValue(service.Resource.Name, out var target))
            {
                // A service's own name is not unique on a network that several Compose files share. A container's name is.
                target.ContainerName ??= service.Resource.Name;
                target.Networks.Add(SharedSites);
            }
        });
    }

    // Compose reads a single dollar sign as the start of one of its own variables. The script must have Unix line endings
    // even when this file is checked out with Windows ones.
    private static string ForCompose(string script) =>
        script.ReplaceLineEndings("\n").Replace("$", "$$", StringComparison.Ordinal);
}
