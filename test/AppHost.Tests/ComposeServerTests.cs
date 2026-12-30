using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposeServerTests
{
    private const string Service = "orders";
    private const string Api = "orders-api";
    private const string Proxy = "orders-proxy";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";

    [Fact]
    public async Task PublishedTheProxyServesTheSiteOverHttpsAndPassesItsRequestsToTheService()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        var proxy = Squeezed(ComposeService(files[ComposeFile], Proxy));
        Assert.Contains("image:\"caddy:2.11\"", proxy, StringComparison.Ordinal);
        Assert.Contains("command:-\"${SITE_HOST}\"-\"orders-api:8080\"", proxy, StringComparison.Ordinal);
        Assert.Contains("-\"80:80\"-\"443:443\"", proxy, StringComparison.Ordinal);
        Assert.Contains("target:\"/data\"source:\"orders-proxy-data\"", proxy, StringComparison.Ordinal);
        Assert.Contains("restart:\"unless-stopped\"", proxy, StringComparison.Ordinal);
        Assert.Contains("orders-api:condition:\"service_started\"", proxy, StringComparison.Ordinal);
    }

    // Caddy logged the whole request when a service was down, with the secret in a calendar feed's path and the visitor's address.
    [Fact]
    public async Task TheProxysLogLeavesOutWhatAVisitorAskedForAndWhoTheyAre()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        AssertLogLeavesOutVisitors(ComposeService(files[ComposeFile], Proxy));
    }

    // Visitors were answered 502 for as long as a deploy took to replace the service's container.
    [Fact]
    public async Task TheProxyWaitsForAServiceThatADeployIsReplacing()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        AssertWaitsForService(ComposeService(files[ComposeFile], Proxy));
    }

    // Docker opened the dashboard on a random port of the host, past its firewall.
    [Fact]
    public async Task TheDashboardTakesAPortOnTheHostOnlyIfTheAppHostGivesItOne()
    {
        Assert.DoesNotContain("ports:", await DashboardAsync(_ => { }), StringComparison.Ordinal);
        Assert.Contains("- \"5000:18888\"", await DashboardAsync(compose => compose.WithDashboard(dashboard => dashboard.WithHostPort(5000))), StringComparison.Ordinal);

        static async Task<string> DashboardAsync(Action<IResourceBuilder<DockerComposeEnvironmentResource>> configure)
        {
            var files = await Model.PublishAsync(builder =>
            {
                var compose = builder.AddDockerComposeEnvironment(Environment);
                configure(compose);
                compose.AddCaddyProxy(Proxy, SiteHost(builder), builder.AddDotnetProject(Api, Model.ApiProject), ProxyNetwork(builder));
            });
            return ComposeService(files[ComposeFile], $"{Environment}-dashboard");
        }
    }

    // The service once refused to start, because the proxy's host name had to be given to WithAllowedHosts too.
    [Fact]
    public async Task PublishedTheServiceAnswersForTheSiteTheProxyServes()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        Assert.Contains("AllowedHosts:\"${SITE_HOST}\"", Squeezed(ComposeService(files[ComposeFile], Api)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublishedTheHostsTheServiceIsGivenStandWhicheverIsCalledFirst(bool proxyFirst)
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            var hosts = ReferenceExpression.Create($"orders.example.com;www.example.com");
            if (!proxyFirst)
            {
                api.WithAllowedHosts(hosts);
            }

            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
            if (proxyFirst)
            {
                api.WithAllowedHosts(hosts);
            }
        });

        Assert.Contains("AllowedHosts:\"orders.example.com;www.example.com\"", Squeezed(ComposeService(files[ComposeFile], Api)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheServiceTrustsTheProxysNetworkAndListensOnThePortTheProxyNames()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        var api = Squeezed(ComposeService(files[ComposeFile], Api));
        Assert.Contains("ASPNETCORE_FORWARDEDHEADERS_ENABLED:\"true\"", api, StringComparison.Ordinal);
        Assert.Contains("ForwardedHeaders__KnownNetworks__0:\"${PROXY_NETWORK}\"", api, StringComparison.Ordinal);
        Assert.Contains("HTTP_PORTS:\"8080\"", api, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APortTheAppHostSetsIsTheOneTheProxyNames()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject).WithEndpoint("http", endpoint => endpoint.TargetPort = 5000);
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        Assert.Contains("command:-\"${SITE_HOST}\"-\"orders-api:5000\"", Squeezed(ComposeService(files[ComposeFile], Proxy)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedWithHealthProbesTheProxyWaitsForTheServiceToBeHealthy()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        Assert.Contains("orders-api:condition:\"service_healthy\"", Squeezed(ComposeService(files[ComposeFile], Proxy)), StringComparison.Ordinal);
    }

    // Docker opened a port on the server for it, past the firewall, so visitors could reach the service without the proxy.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AServiceWithExternalEndpointsTakesNoPortOnTheHostWhicheverIsCalledFirst(bool proxyFirst)
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            if (!proxyFirst)
            {
                api.WithExternalHttpEndpoints();
            }

            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
            if (proxyFirst)
            {
                api.WithExternalHttpEndpoints();
            }
        });

        var api = Squeezed(ComposeService(files[ComposeFile], Api));
        Assert.DoesNotContain("ports:", api, StringComparison.Ordinal);
        Assert.Contains("expose:-\"8080\"", api, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APortTheAppHostAddsToTheComposeServiceIsKept()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var compose = builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishAsDockerComposeService((_, service) => service.Ports.Add("127.0.0.1:5000:8080"));
            compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));
        });

        Assert.Contains("ports:-\"127.0.0.1:5000:8080\"", Squeezed(ComposeService(files[ComposeFile], Api)), StringComparison.Ordinal);
    }

    [Fact]
    public void RunHereNoProxyIsAdded()
    {
        var builder = Model.CreateBuilder();
        var compose = builder.AddDockerComposeEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var proxy = compose.AddCaddyProxy(Proxy, SiteHost(builder), api, ProxyNetwork(builder));

        Assert.DoesNotContain(proxy.Resource, builder.Resources);
    }

    [Fact]
    public async Task PublishedLongRunningServicesRestartAndTheMigrationJobDoesNot()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithServicesRestartedUnlessStopped();
            var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);
        });

        var compose = files[ComposeFile];
        Assert.Contains("restart:\"unless-stopped\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
        Assert.Contains("restart:\"unless-stopped\"", Squeezed(ComposeService(compose, "orders-postgres")), StringComparison.Ordinal);
        Assert.DoesNotContain("restart:", Squeezed(ComposeService(compose, "orders-migrations")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARestartPolicyTheAppHostSetsIsKept()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithServicesRestartedUnlessStopped();
            builder.AddDotnetProject(Api, Model.ApiProject).PublishAsDockerComposeService((_, service) => service.Restart = "always");
        });

        Assert.Contains("restart:\"always\"", Squeezed(ComposeService(files[ComposeFile], Api)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedEveryServiceLogsToTheJournalUnlessTheAppHostSaysOtherwise()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithJournaldLogging();
            builder.AddServiceDatabase(Service, Model.MigrationsProject);
            builder.AddDotnetProject(Api, Model.ApiProject)
                .PublishAsDockerComposeService((_, service) => service.Logging = new Logging { Driver = "local" });
        });

        var compose = files[ComposeFile];
        Assert.Contains("logging:driver:\"journald\"options:tag:\"{{.Name}}\"", Squeezed(ComposeService(compose, "orders-postgres")), StringComparison.Ordinal);
        Assert.Contains("logging:driver:\"journald\"", Squeezed(ComposeService(compose, "orders-migrations")), StringComparison.Ordinal);
        Assert.Contains("logging:driver:\"local\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
    }

    private static IResourceBuilder<ParameterResource> SiteHost(IDistributedApplicationBuilder builder) =>
        builder.AddParameter("site-host", "orders.example.com", publishValueAsDefault: true);

    private static IResourceBuilder<ParameterResource> ProxyNetwork(IDistributedApplicationBuilder builder) =>
        builder.AddParameter("proxy-network", ComposeProxyBuilderExtensions.DockerNetworks, publishValueAsDefault: true);
}
