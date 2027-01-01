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
    private const string SiteVariable = "SITE_NAME";
    private const string HostVariable = "SITE_HOST";
    private const string UpstreamVariable = "SITE_UPSTREAM";

    // Written on each start, so the proxy's version decides it. The jobs copy it, because a reload replaces every setting.
    private const string ProxyScript = $$"""
        set -eu
        cat > /sites/Caddyfile << 'END'
        {
        	admin unix//sites/admin.sock
        {{ComposeProxyBuilderExtensions.LogWithoutVisitors}}
        }

        import *.caddy
        END
        exec caddy run --config /sites/Caddyfile --adapter caddyfile
        """;

    // Has Caddy load a copy of the sites with this one changed, and changes the volume only once Caddy has accepted it. A
    // file that Caddy refuses would otherwise stop every site when the proxy next starts.
    private const string SiteScript = $$"""
        set -eu
        site="/sites/$SITE_NAME.caddy"
        exec 9> /sites/lock
        flock 9
        next="$(mktemp -d)"
        cp /sites/Caddyfile "$next"
        for other in /sites/*.caddy; do
          if [ -e "$other" ] && [ "$other" != "$site" ]; then cp "$other" "$next"; fi
        done
        reload() { caddy reload --config "$next/Caddyfile" --adapter caddyfile --address unix//sites/admin.sock; }
        case "$1" in
          add)
            printf '%s {\n\treverse_proxy %s {\n\t\t{{ComposeProxyBuilderExtensions.WaitForService}}\n\t}\n}\n' "$SITE_HOST" "$SITE_UPSTREAM" > "$next/$SITE_NAME.caddy"
            reload
            cp "$next/$SITE_NAME.caddy" "$site.new"
            mv "$site.new" "$site"
            echo "The proxy serves $SITE_HOST from $SITE_UPSTREAM."
            ;;
          remove)
            reload
            rm -f "/sites/$SITE_NAME.caddy"
            echo "The proxy no longer serves $SITE_HOST."
            ;;
          *)
            echo "The command is '$1'; expected 'add' or 'remove'." >&2
            exit 2
            ;;
        esac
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
    /// Publish the proxy from an app host of its own, and start it before the first site. It serves nothing until a site
    /// that <c>AddCaddySite</c> adds is deployed. Its Compose file creates the network and the volume that the sites use,
    /// both named <c>caddy_sites</c>, so a server holds one shared proxy. The names come from the Compose project's, which
    /// the file sets to <c>caddy</c>: started with another, such as with <c>--project-name</c>, no site finds the proxy.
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
            .AddContainer(name, ComposeProxyBuilderExtensions.CaddyImage, ComposeProxyBuilderExtensions.CaddyTag)
            .WithComputeEnvironment(compose)
            .PublishAsDockerComposeService((_, proxy) =>
            {
                proxy.Entrypoint = [ComposeProxyBuilderExtensions.Shell, "-c", ComposeProxyBuilderExtensions.ForCompose(ProxyScript)];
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
    /// Has the server's shared Caddy proxy serve <paramref name="siteHost"/> over HTTPS and forward its requests to
    /// <paramref name="service"/>, which trusts the proxy's forwarded headers, when the app host publishes to Docker
    /// Compose. When the app host runs, adds nothing.
    /// </summary>
    /// <param name="compose">The Compose environment the service is published to.</param>
    /// <param name="name">The name of the resource and Compose service of the job that adds the site to the proxy.</param>
    /// <param name="siteHost">A parameter whose value is the host name the site is served at, such as <c>orders.example.com</c>.</param>
    /// <param name="service">The service the proxy forwards requests to, which calls <c>AddWebDefaults</c>.</param>
    /// <returns>
    /// The job's resource builder, for changing its image tag, <c>2.11</c> by default, or its Compose service. When the app
    /// host runs, the resource is not in the model, so changing it does nothing.
    /// </returns>
    /// <exception cref="InvalidOperationException">
    /// The app host is publishing and <paramref name="service"/> has no <c>http</c> endpoint.
    /// </exception>
    /// <remarks>
    /// <para>
    /// The proxy that <c>AddSharedCaddyProxy</c> adds must be running on the server. Each <c>docker compose up</c> runs the
    /// job after the service has started, or, when the service has a healthcheck, such as the one <c>WithHealthProbes</c>
    /// adds, after the service is healthy. The proxy goes on serving the other sites. <c>docker compose wait &lt;name&gt;</c>
    /// exits with the job's exit code. The job fails, and changes nothing, if the proxy refuses the site, such as for a host
    /// name that another site has.
    /// </para>
    /// <para>
    /// While the service cannot be reached, such as while a deploy replaces its container, the proxy holds each request and
    /// tries again for up to 20 seconds before it answers 502. A <c>GET</c> request whose connection breaks before the
    /// answer is sent again too, several times a second if it keeps breaking. The service receives any other request once.
    /// </para>
    /// <para>
    /// To remove the site, run <c>docker compose run --rm --no-deps &lt;name&gt; remove</c> and then
    /// <c>docker compose down</c>. Without the first, the proxy answers 502 for the site's host name and still renews its
    /// certificate.
    /// </para>
    /// <para>
    /// The service, and nothing else in the Compose file, joins the network <c>caddy_sites</c>, where the other sites'
    /// services can reach it too. It trusts the forwarded headers of that network only, so another site's service can claim
    /// any visitor's address to it, but cannot sign in as anyone. Put only sites that you trust on one server. Its container gets the service's
    /// name, unless the app host sets another. Docker refuses to start two containers with one name, so two sites on a
    /// server cannot both name their service <c>api</c>.
    /// </para>
    /// <para>
    /// As with <c>AddCaddyProxy</c>, publish no <c>AAAA</c> record for the site. The service's <c>http</c> endpoint gets the target port <c>8080</c> when the app host
    /// sets none, the service answers for <paramref name="siteHost"/>, unless <c>AllowedHosts</c> is set for it, and it
    /// takes no port on the host, even if it calls <c>WithExternalHttpEndpoints</c>. The Aspire dashboard takes none
    /// either, unless the app host gives it one with <c>WithHostPort</c>.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<ContainerResource> AddCaddySite(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose,
        [ResourceName] string name,
        IResourceBuilder<ParameterResource> siteHost,
        IResourceBuilder<DotnetProjectResource> service)
    {
        var builder = compose.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return builder.CreateResourceBuilder(new ContainerResource(name));
        }

        service.PublishBehindComposeProxy(SitesNetwork);
        var endpoint = service.AnswerForSite(name, siteHost);
        service.TakeNoPortOnTheHost();
        compose.ExposeNoUnusedPort(service);
        compose.WaitForHealthy(name, service);
        compose.TakeNoPortForTheDashboard();
        compose.ConfigureComposeFile(file =>
        {
            file.Networks[SharedSites] = new Network { Name = SharedSites, External = true };
            file.Volumes[SharedSites] = new Volume { Name = SharedSites, External = true };
            if (file.Services.TryGetValue(service.Resource.Name, out var target) && file.Services.TryGetValue(name, out var job))
            {
                // A service's own name is not unique on a network that several Compose files share. A container's name is.
                target.ContainerName ??= service.Resource.Name;
                target.Networks.Add(SharedSites);
                job.Environment[SiteVariable] = target.ContainerName;
                job.Environment[UpstreamVariable] = $"{target.ContainerName}:{endpoint.TargetPort}";
            }
        });

        return builder
            .AddContainer(name, ComposeProxyBuilderExtensions.CaddyImage, ComposeProxyBuilderExtensions.CaddyTag)
            .WithComputeEnvironment(compose)
            .WithEnvironment(HostVariable, siteHost)
            .PublishAsDockerComposeService((_, job) =>
            {
                // The last part is the script's own name, so that the command is its first argument.
                job.Entrypoint = [ComposeProxyBuilderExtensions.Shell, "-c", ComposeProxyBuilderExtensions.ForCompose(SiteScript), name];
                job.Command = ["add"];
            })
            .PublishAsComposeJob(ComposeJobStart.OnDeploy)
            .WithVolume(SharedSites, SitesFolder)
            .WaitFor(service);
    }
}
