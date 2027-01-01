using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposeSharedProxyTests
{
    private const string Service = "orders";
    private const string Api = "orders-api";
    private const string Site = "orders-site";
    private const string Proxy = "caddy";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";
    private const string SitesNetwork = "-\"caddy_sites\"";

    // Aspire writes no name for a network or a volume, so Compose names them after the project, and no site found them.
    [Fact]
    public async Task TheProxysFileMakesTheNetworkAndTheVolumeThatEachSitesFileExpectsToFind()
    {
        var proxy = Squeezed(await PublishProxyAsync());
        var site = Squeezed(await PublishSiteAsync());

        Assert.StartsWith("name:\"caddy\"", proxy, StringComparison.Ordinal);
        Assert.Contains("sites:driver:\"bridge\"ipam:config:-subnet:\"10.199.80.0/24\"", proxy, StringComparison.Ordinal);
        Assert.Contains("sites:driver:\"local\"", proxy, StringComparison.Ordinal);
        Assert.Equal(2, Occurrences(site, "caddy_sites:external:true"));
    }

    [Fact]
    public async Task TheProxyTakesTheServersPortsAndASiteTakesNone()
    {
        var proxy = Squeezed(ComposeService(await PublishProxyAsync(), Proxy));

        Assert.Contains("image:\"caddy:2.11\"", proxy, StringComparison.Ordinal);
        Assert.Contains("-\"80:80\"-\"443:443\"", proxy, StringComparison.Ordinal);
        Assert.Contains("target:\"/data\"source:\"caddy-data\"", proxy, StringComparison.Ordinal);
        Assert.Contains("target:\"/sites\"source:\"sites\"", proxy, StringComparison.Ordinal);
        Assert.Contains("restart:\"unless-stopped\"", proxy, StringComparison.Ordinal);
        Assert.DoesNotContain("ports:", Squeezed(await PublishSiteAsync(api => api.WithExternalHttpEndpoints())), StringComparison.Ordinal);
    }

    // Aspire exposed the launch profile's https endpoint at ${ORDERS_API_PORT}, a setting that the server had to have.
    [Fact]
    public async Task ASitesServiceExposesNoPortThatIsASetting()
    {
        var api = ComposeService(await PublishSiteAsync(), Api);

        Assert.Contains("- \"8080\"", api, StringComparison.Ordinal);
        Assert.DoesNotContain("ORDERS_API_PORT", api, StringComparison.Ordinal);
    }

    // Docker opened the dashboard on a random port of the host, past its firewall.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NeitherTheProxysNorASitesDashboardTakesAPortOnTheHost(bool isProxy)
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            if (isProxy)
            {
                compose.AddSharedCaddyProxy(Proxy);
                return;
            }

            compose.AddCaddySite("orders-site", builder.AddParameter("site-host"), builder.AddDotnetProject("orders-api", Model.ApiProject));
        });

        Assert.DoesNotContain("ports:", ComposeService(files["docker-compose.yaml"], $"{Environment}-dashboard"), StringComparison.Ordinal);
    }

    // Caddy logged the whole request when a site was down, with the secret in a calendar feed's path and the visitor's address.
    [Fact]
    public async Task TheProxysLogLeavesOutWhatAVisitorAskedForAndWhoTheyAre() =>
        AssertLogLeavesOutVisitors(ComposeService(await PublishProxyAsync(), Proxy));

    [Fact]
    public async Task ASitesJobGivesTheProxyItsHostNameAndServiceOnceTheServiceIsHealthy()
    {
        var job = Squeezed(ComposeService(await PublishSiteAsync(), Site));

        Assert.Contains("SITE_HOST:\"${SITE_HOST}\"", job, StringComparison.Ordinal);
        Assert.Contains("SITE_NAME:\"orders-api\"", job, StringComparison.Ordinal);
        Assert.Contains("SITE_UPSTREAM:\"orders-api:8080\"", job, StringComparison.Ordinal);
        Assert.Contains("command:-\"add\"", job, StringComparison.Ordinal);
        Assert.Contains("target:\"/sites\"source:\"caddy_sites\"", job, StringComparison.Ordinal);
        Assert.Contains("orders-api:condition:\"service_healthy\"", job, StringComparison.Ordinal);
        Assert.Contains("restart:\"no\"", job, StringComparison.Ordinal);
    }

    // Visitors were answered 502 for as long as a deploy took to replace the service's container.
    [Fact]
    public async Task TheProxyWaitsForAServiceThatADeployIsReplacing() =>
        AssertWaitsForService(ComposeService(await PublishSiteAsync(), Site));

    // The database would otherwise be reachable from every other site on the server.
    [Fact]
    public async Task OnlyTheServiceJoinsTheNetworkThatTheSitesShare()
    {
        var compose = await PublishSiteAsync();

        Assert.Contains("networks:-\"aspire\"-\"caddy_sites\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
        foreach (var other in new[] { "orders-postgres", "orders-migrations", Site })
        {
            var service = Squeezed(ComposeService(compose, other));
            Assert.Contains("networks:-\"aspire\"", service, StringComparison.Ordinal);
            Assert.DoesNotContain(SitesNetwork, service, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task TheServiceAnswersForTheSiteAndTrustsForwardedHeadersOnlyFromTheSharedNetwork()
    {
        var api = Squeezed(ComposeService(await PublishSiteAsync(), Api));

        Assert.Contains("AllowedHosts:\"${SITE_HOST}\"", api, StringComparison.Ordinal);
        Assert.Contains("ASPNETCORE_FORWARDEDHEADERS_ENABLED:\"true\"", api, StringComparison.Ordinal);
        Assert.Contains("ForwardedHeaders__KnownNetworks__0:\"10.199.80.0/24\"", api, StringComparison.Ordinal);
        Assert.Contains("HTTP_PORTS:\"8080\"", api, StringComparison.Ordinal);
    }

    // Two apps' services named "api" would share one DNS name on the network, so a visitor of one could reach the other.
    [Theory]
    [InlineData(null, "orders-api")]
    [InlineData("orders-web", "orders-web")]
    public async Task TheProxyReachesTheServiceByItsContainersNameWhichDockerKeepsUnique(string? given, string expected)
    {
        var compose = await PublishSiteAsync(api =>
        {
            if (given is not null)
            {
                api.PublishAsDockerComposeService((_, service) => service.ContainerName = given);
            }
        });

        Assert.Contains($"container_name:\"{expected}\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
        var job = Squeezed(ComposeService(compose, Site));
        Assert.Contains($"SITE_NAME:\"{expected}\"", job, StringComparison.Ordinal);
        Assert.Contains($"SITE_UPSTREAM:\"{expected}:8080\"", job, StringComparison.Ordinal);
    }

    // Compose would replace a single dollar sign and the name after it with a variable of its own, usually empty.
    [Fact]
    public async Task ComposeLeavesTheScriptsOwnVariablesAlone()
    {
        foreach (var (compose, service) in new[] { (await PublishProxyAsync(), Proxy), (await PublishSiteAsync(), Site) })
        {
            var entrypoint = ComposeService(compose, service).Split("entrypoint:")[1].Split("\n    environment:")[0];
            Assert.Contains("set -eu", entrypoint, StringComparison.Ordinal);
            Assert.DoesNotContain("$", entrypoint.Replace("$$", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RunHereNeitherAProxyNorASiteIsAdded()
    {
        var builder = Model.CreateBuilder();
        var compose = builder.AddDockerComposeEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var proxy = compose.AddSharedCaddyProxy(Proxy);
        var site = compose.AddCaddySite(Site, SiteHost(builder), api);

        Assert.DoesNotContain(proxy.Resource, builder.Resources);
        Assert.DoesNotContain(site.Resource, builder.Resources);
    }

    private static async Task<string> PublishProxyAsync()
    {
        var files = await Model.PublishAsync(builder => builder.AddDockerComposeEnvironment("server").WithDashboard(false).AddSharedCaddyProxy(Proxy));
        return files[ComposeFile];
    }

    private static async Task<string> PublishSiteAsync(Action<IResourceBuilder<DotnetProjectResource>>? configure = null)
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment).WithDashboard(false).WithServicesRestartedUnlessStopped();
            var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);
            var api = builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database).WithHealthProbes();
            configure?.Invoke(api);
            compose.AddCaddySite(Site, SiteHost(builder), api);
        });

        return files[ComposeFile];
    }

    private static IResourceBuilder<ParameterResource> SiteHost(IDistributedApplicationBuilder builder) =>
        builder.AddParameter("site-host", "orders.example.com", publishValueAsDefault: true);
}
