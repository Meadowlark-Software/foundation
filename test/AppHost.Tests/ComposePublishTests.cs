using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposePublishTests
{
    private const string Service = "orders";
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";

    [Fact]
    public async Task PublishedToComposeTheServerIsCheckedOverTcpAndTheMigrationsWaitForItToPass()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddServiceDatabase(Service, Model.MigrationsProject);
        });

        var server = Squeezed(ComposeService(files[ComposeFile], "orders-postgres"));
        var migrations = Squeezed(ComposeService(files[ComposeFile], "orders-migrations"));
        Assert.Contains("healthcheck:test:-\"CMD\"-\"pg_isready\"-\"--host\"-\"127.0.0.1\"-\"--port\"-\"5432\"", server, StringComparison.Ordinal);
        Assert.Contains("orders-postgres:condition:\"service_healthy\"", migrations, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHealthcheckTheAppHostGivesTheServerIsKept()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddServiceDatabase(Service, Model.MigrationsProject).Server
                .PublishAsDockerComposeService((_, service) => service.Healthcheck = new Healthcheck { Test = ["CMD", "true"], Timeout = "5s", Interval = "10s", Retries = 3, StartPeriod = "5s" });
        });

        var server = Squeezed(ComposeService(files[ComposeFile], "orders-postgres"));
        Assert.Contains("test:-\"CMD\"-\"true\"", server, StringComparison.Ordinal);
        Assert.DoesNotContain("pg_isready", server, StringComparison.Ordinal);
    }

    // Nothing created the database, so the migration job stopped on a new server: database "orders" does not exist.
    [Fact]
    public async Task PublishedToComposeTheServerCreatesTheDatabaseTheMigrationsConnectTo()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddServiceDatabase(Service, Model.MigrationsProject);
        });

        var server = Squeezed(ComposeService(files[ComposeFile], "orders-postgres"));
        var migrations = Squeezed(ComposeService(files[ComposeFile], "orders-migrations"));
        Assert.Contains("POSTGRES_DB:\"orders\"", server, StringComparison.Ordinal);
        Assert.Contains("Database=orders\"", migrations, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADatabaseTheAppHostHasTheServerCreateIsKept()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddServiceDatabase(Service, Model.MigrationsProject).Server.WithEnvironment("POSTGRES_DB", "archive");
        });

        var server = Squeezed(ComposeService(files[ComposeFile], "orders-postgres"));
        Assert.Contains("POSTGRES_DB:\"archive\"", server, StringComparison.Ordinal);
        Assert.DoesNotContain("POSTGRES_DB:\"orders\"", server, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunHereTheServerIsNotToldToCreateTheDatabase()
    {
        var database = Model.CreateBuilder().AddServiceDatabase(Service, Model.MigrationsProject);

        Assert.DoesNotContain("POSTGRES_DB", (await Model.EnvironmentAsync(database.Server.Resource)).Keys);
    }

    [Fact]
    public void PublishedTheVolumeIsNamedForTheServiceAndRunHereForTheAppHost()
    {
        Assert.Equal("orders-postgres-data", VolumeOf(Model.CreatePublishBuilder()));
        Assert.NotEqual("orders-postgres-data", VolumeOf(Model.CreateBuilder()));
    }

    [Fact]
    public async Task PublishedTheAllowedHostsAreJoinedAndRunHereNoneAreSet()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            var site = builder.AddParameter("site-host", "orders.example.com", publishValueAsDefault: true);
            builder.AddDotnetProject(Api, Model.ApiProject)
                .WithAllowedHosts(ReferenceExpression.Create($"{site}"), ReferenceExpression.Create($"www.orders.example.com"));
        });

        Assert.Contains("AllowedHosts:\"${SITE_HOST};www.orders.example.com\"", Squeezed(ComposeService(files[ComposeFile], Api)), StringComparison.Ordinal);

        var run = Model.CreateBuilder();
        var api = run.AddDotnetProject(Api, Model.ApiProject).WithAllowedHosts(ReferenceExpression.Create($"orders.example.com"));
        Assert.DoesNotContain("AllowedHosts", (await Model.EnvironmentAsync(api.Resource)).Keys);
    }

    [Fact]
    public async Task PublishedToComposeBehindAProxyTheServiceTrustsItsNetworkAndOnAzureItDoesNot()
    {
        var compose = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks);
        });
        var azure = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks);
        });

        var service = Squeezed(ComposeService(compose[ComposeFile], Api));
        Assert.Contains("ASPNETCORE_FORWARDEDHEADERS_ENABLED:\"true\"", service, StringComparison.Ordinal);
        Assert.Contains("ForwardedHeaders__KnownNetworks__0:\"172.16.0.0/12\"", service, StringComparison.Ordinal);
        Assert.DoesNotContain(azure.Values, text => text.Contains("KnownNetworks", StringComparison.Ordinal));
    }

    [Fact]
    public void AProxyNetworkThatIsNotANetworkIsRefused() =>
        Assert.Throws<ArgumentException>(() =>
            Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindComposeProxy("172.16.0.0"));

    private static string? VolumeOf(IDistributedApplicationBuilder builder) =>
        builder.AddServiceDatabase(Service, Model.MigrationsProject).Server.Resource.Annotations
            .OfType<ContainerMountAnnotation>().Single().Source;
}
