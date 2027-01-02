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
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";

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
}
