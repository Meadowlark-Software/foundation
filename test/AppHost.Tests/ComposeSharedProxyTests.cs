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
    private const string Proxy = "caddy";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";
    private const string SitesNetwork = "-\"caddy_sites\"";

    // Aspire writes no name for a network, so Compose names it after the project, and no site found it.
    [Fact]
    public async Task TheProxysFileMakesTheNetworkThatEachSitesFileExpectsToFind()
    {
        var proxy = Squeezed(await PublishProxyAsync());
        var site = Squeezed(await PublishSiteAsync());

        Assert.StartsWith("name:\"caddy\"", proxy, StringComparison.Ordinal);
        Assert.Contains("sites:driver:\"bridge\"ipam:config:-subnet:\"10.199.80.0/24\"", proxy, StringComparison.Ordinal);
        Assert.Contains("sites:driver:\"local\"", proxy, StringComparison.Ordinal);
        Assert.Contains("networks:aspire:driver:\"bridge\"caddy_sites:external:true", site, StringComparison.Ordinal);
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

            compose.AddCaddySite(builder.AddParameter("site-host"), builder.AddDotnetProject("orders-api", Model.ApiProject));
        });

        Assert.DoesNotContain("ports:", ComposeService(files["docker-compose.yaml"], $"{Environment}-dashboard"), StringComparison.Ordinal);
    }

    // Caddy logged the whole request when a site was down, with the secret in a calendar feed's path and the visitor's address.
    [Fact]
    public async Task TheProxysLogLeavesOutWhatAVisitorAskedForAndWhoTheyAre() =>
        AssertLogLeavesOutVisitors(ComposeService(await PublishProxyAsync(), Proxy));

    // A job in the site's file mounted the volume with the proxy's admin socket, so whoever could deploy one site could read every
    // site's certificate and take every site's visitors.
    [Fact]
    public async Task ASitesFileCannotChangeTheProxy()
    {
        var site = await PublishSiteAsync();

        Assert.Equal(1, Occurrences(Squeezed(site), "caddy_sites:external:true"));
        Assert.DoesNotContain("admin.sock", site, StringComparison.Ordinal);
        Assert.DoesNotContain("source: \"caddy_sites\"", site, StringComparison.Ordinal);
        Assert.DoesNotContain("image: \"caddy", site, StringComparison.Ordinal);
    }

    // The database would otherwise be reachable from every other site on the server.
    [Fact]
    public async Task OnlyTheServiceJoinsTheNetworkThatTheSitesShare()
    {
        var compose = await PublishSiteAsync();

        Assert.Contains("networks:-\"aspire\"-\"caddy_sites\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
        foreach (var other in new[] { "orders-postgres", "orders-migrations" })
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheHostsTheServiceIsGivenStandWhicheverIsCalledFirst(bool siteFirst)
    {
        var compose = await PublishSiteAsync(Answer, siteFirst);

        Assert.Contains("AllowedHosts:\"orders.example.com;www.example.com\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);

        static void Answer(IResourceBuilder<DotnetProjectResource> api) =>
            api.WithAllowedHosts(ReferenceExpression.Create($"orders.example.com;www.example.com"));
    }

    [Fact]
    public async Task ThePortTheAppHostGivesTheServiceIsTheOneTheProxyFinds()
    {
        var compose = await PublishSiteAsync(api => api.WithEndpoint("http", endpoint => endpoint.TargetPort = 5000));

        Assert.Contains("HTTP_PORTS:\"5000\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
    }

    // Docker opened a port on the server for it, past the firewall, so visitors could reach the service without the proxy.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AServiceWithExternalEndpointsTakesNoPortOnTheHostWhicheverIsCalledFirst(bool siteFirst)
    {
        var compose = await PublishSiteAsync(api => api.WithExternalHttpEndpoints(), siteFirst);

        Assert.DoesNotContain("ports:", ComposeService(compose, Api), StringComparison.Ordinal);
    }

    [Fact]
    public async Task APortTheAppHostAddsToTheComposeServiceIsKept()
    {
        var compose = await PublishSiteAsync(api => api.PublishAsDockerComposeService((_, service) => service.Ports.Add("127.0.0.1:5000:8080")));

        Assert.Contains("ports:-\"127.0.0.1:5000:8080\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDashboardKeepsAPortThatTheAppHostGivesIt()
    {
        var files = await Model.PublishAsync(builder => builder
            .AddDockerComposeEnvironment(Environment)
            .WithDashboard(dashboard => dashboard.WithHostPort(5000))
            .AddCaddySite(SiteHost(builder), builder.AddDotnetProject(Api, Model.ApiProject)));

        Assert.Contains("- \"5000:18888\"", ComposeService(files[ComposeFile], $"{Environment}-dashboard"), StringComparison.Ordinal);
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
    }

    // Compose would replace a single dollar sign and the name after it with a variable of its own, usually empty.
    [Fact]
    public async Task ComposeLeavesTheScriptsOwnVariablesAlone()
    {
        var entrypoint = ComposeService(await PublishProxyAsync(), Proxy).Split("entrypoint:")[1].Split("\n    ports:")[0];

        Assert.Contains("set -eu", entrypoint, StringComparison.Ordinal);
        Assert.DoesNotContain("$", entrypoint.Replace("$$", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void RunHereNoProxyIsAddedAndTheServiceStaysAsItIs()
    {
        var builder = Model.CreateBuilder();
        var compose = builder.AddDockerComposeEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var proxy = compose.AddSharedCaddyProxy(Proxy);
        var annotations = api.Resource.Annotations.Count;
        compose.AddCaddySite(SiteHost(builder), api);

        Assert.DoesNotContain(proxy.Resource, builder.Resources);
        Assert.Equal(annotations, api.Resource.Annotations.Count);
    }

    private static async Task<string> PublishProxyAsync()
    {
        var files = await Model.PublishAsync(builder => builder.AddDockerComposeEnvironment("server").WithDashboard(false).AddSharedCaddyProxy(Proxy));
        return files[ComposeFile];
    }

    private static async Task<string> PublishSiteAsync(Action<IResourceBuilder<DotnetProjectResource>>? configure = null, bool siteFirst = false)
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment).WithDashboard(false).WithServicesRestartedUnlessStopped();
            var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);
            var api = builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database).WithHealthProbes();
            if (!siteFirst)
            {
                configure?.Invoke(api);
            }

            compose.AddCaddySite(SiteHost(builder), api);
            if (siteFirst)
            {
                configure?.Invoke(api);
            }
        });

        return files[ComposeFile];
    }

    private static IResourceBuilder<ParameterResource> SiteHost(IDistributedApplicationBuilder builder) =>
        builder.AddParameter("site-host", "orders.example.com", publishValueAsDefault: true);
}
