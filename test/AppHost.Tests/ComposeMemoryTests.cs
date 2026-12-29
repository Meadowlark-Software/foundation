using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes.Swarm;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposeMemoryTests
{
    private const string Service = "orders";
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";

    [Fact]
    public async Task EachResourceGetsItsOwnLimitAndOneWithoutTheCallGetsNone()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);
            database.Server.WithComposeMemoryLimit(1024);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database).WithComposeMemoryLimit(512);
        });

        var compose = files[ComposeFile];
        Assert.Contains("deploy:resources:limits:memory:\"512M\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
        Assert.Contains("deploy:resources:limits:memory:\"1024M\"", Squeezed(ComposeService(compose, "orders-postgres")), StringComparison.Ordinal);
        Assert.DoesNotContain("memory:", Squeezed(ComposeService(compose, "orders-migrations")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALimitTheAppHostSetsOnTheComposeServiceIsKeptWhicheverIsCalledFirst(bool limitFirst)
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject);
            if (limitFirst)
            {
                api.WithComposeMemoryLimit(512);
            }

            api.PublishAsDockerComposeService((_, service) =>
                service.Deploy = new Deploy { Resources = new Resources { Limits = new ResourceSpec { Cpus = "0.5", Memory = "2G" } } });
            if (!limitFirst)
            {
                api.WithComposeMemoryLimit(512);
            }
        });

        var api = Squeezed(ComposeService(files[ComposeFile], Api));
        Assert.Contains("cpus:\"0.5\"", api, StringComparison.Ordinal);
        Assert.Contains("memory:\"2G\"", api, StringComparison.Ordinal);
    }

    // An app that is published to either target calls it for both.
    [Fact]
    public async Task PublishedToAzureTheResourceIsPublishedAsItWouldBeWithoutTheCall()
    {
        Assert.Equal(await PublishToAzureAsync(_ => { }), await PublishToAzureAsync(api => api.WithComposeMemoryLimit(512)));
    }

    [Fact]
    public async Task RunHereTheResourceIsUnchanged()
    {
        var builder = Model.CreateBuilder();
        builder.AddDockerComposeEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithComposeMemoryLimit(512);

        await Model.StartingAsync(builder);

        Assert.DoesNotContain(api.Resource.Annotations, annotation => annotation is DockerComposeServiceCustomizationAnnotation);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ALimitThatIsNotPositiveIsRefused(int mebibytes)
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);

        Assert.Throws<ArgumentOutOfRangeException>(() => api.WithComposeMemoryLimit(mebibytes));
    }

    private static Task<IReadOnlyDictionary<string, string>> PublishToAzureAsync(Action<IResourceBuilder<DotnetProjectResource>> configure) =>
        Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            configure(builder.AddDotnetProject(Api, Model.ApiProject));
        });
}
