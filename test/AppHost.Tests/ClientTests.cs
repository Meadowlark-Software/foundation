using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Tests;

/// <summary>The client a service serves: run on its development server here, built into the service's image when published.</summary>
public sealed class ClientTests
{
    private const string Api = "orders-api";
    private const string Client = "orders-client";
    private const string BuildDirectory = "dist/orders-app/browser";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";
    private const int DevServerPort = 4200;

    // A client of its own, with a package.json, as the template's app host directory has none beside it.
    private static readonly string ClientDirectory = Path.Combine(RepositoryRoot, "test", "AppHost.Tests", "TestClient");

    public static TheoryData<string> OutsideBuildDirectories => ["", "/", "/app/dist", "../dist", "dist/../../secrets", "./dist"];

    [Fact]
    public void RunTheClientIsItsDevelopmentServerStartedAfterTheService()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var client = api.WithClient(Client, ClientDirectory, BuildDirectory);

        Assert.Equal(Client, client.Resource.Name);
        Assert.Equal("start", Assert.Single(client.Resource.Annotations.OfType<JavaScriptRunScriptAnnotation>()).ScriptName);
        Assert.Contains(Model.Waits(client.Resource), wait => wait.Resource == api.Resource);
        var endpoint = Assert.Single(client.Resource.Annotations.OfType<EndpointAnnotation>());
        Assert.Equal("http", endpoint.UriScheme);
        Assert.True(endpoint.IsExternal);
        Assert.Null(endpoint.Port);
        Assert.Empty(api.Resource.Annotations.OfType<ContainerFilesDestinationAnnotation>());
    }

    [Fact]
    public async Task RunTheClientIsToldItsPortAndTheServicesAddressToPassTheApisPathsOn()
    {
        var builder = Model.CreateBuilder();
        var client = builder.AddDotnetProject(Api, Model.ApiProject).WithClient(Client, ClientDirectory, BuildDirectory);

        var environment = await Model.EnvironmentAsync(client.Resource);

        Assert.Contains(ClientBuilderExtensions.PortVariable, environment.Keys);
        Assert.Contains(environment, variable => variable.Key.StartsWith($"services__{Api}__http__", StringComparison.Ordinal));
    }

    [Fact]
    public void RunTheOptionsGiveTheScriptAndTheDevelopmentPort()
    {
        var builder = Model.CreateBuilder();

        var client = builder
            .AddDotnetProject(Api, Model.ApiProject)
            .WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { RunScript = "dev", DevServerPort = DevServerPort });

        Assert.Equal("dev", Assert.Single(client.Resource.Annotations.OfType<JavaScriptRunScriptAnnotation>()).ScriptName);
        Assert.Equal(DevServerPort, Assert.Single(client.Resource.Annotations.OfType<EndpointAnnotation>()).Port);
    }

    [Fact]
    public void RunADevelopmentServerThatNeedsNothingFromTheServiceStartsBesideIt()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var client = api.WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { WaitsForService = false });

        Assert.DoesNotContain(Model.Waits(client.Resource), wait => wait.Resource == api.Resource);
        Assert.Contains(client.Resource.Annotations.OfType<ResourceRelationshipAnnotation>(), relationship => relationship.Resource == api.Resource);
    }

    [Fact]
    public void PublishedTheBuildIsCopiedIntoTheServicesImageAsItsWebRoot()
    {
        var builder = Model.CreatePublishBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var client = api.WithClient(Client, ClientDirectory, BuildDirectory);

        var copy = Assert.Single(api.Resource.Annotations.OfType<ContainerFilesDestinationAnnotation>());
        Assert.Same(client.Resource, copy.Source);
        Assert.Equal("./wwwroot", copy.DestinationPath);
        Assert.Equal($"/app/{BuildDirectory}", Assert.Single(client.Resource.Annotations.OfType<ContainerFilesSourceAnnotation>()).SourcePath);
        Assert.Empty(client.Resource.Annotations.OfType<EndpointAnnotation>());
    }

    [Fact]
    public void PublishedADockerfileOfTheClientsOwnBuildsItFromTheDirectoryGiven()
    {
        var builder = Model.CreatePublishBuilder();

        var client = builder
            .AddDotnetProject(Api, Model.ApiProject)
            .WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { PublishDockerfile = "../../publish.Dockerfile", PublishContext = "../.." });

        var build = Assert.Single(client.Resource.Annotations.OfType<DockerfileBuildAnnotation>());
        Assert.Equal(Path.GetFullPath("../..", builder.AppHostDirectory), build.ContextPath);
        Assert.Equal(Path.GetFullPath("../../publish.Dockerfile", builder.AppHostDirectory), build.DockerfilePath);
    }

    [Theory]
    [InlineData("dist\\orders-app\\browser")]
    [InlineData("dist/orders-app/browser/")]
    public void PublishedABuildDirectoryIsReadWithEitherSlash(string buildDirectory)
    {
        var builder = Model.CreatePublishBuilder();

        var client = builder.AddDotnetProject(Api, Model.ApiProject).WithClient(Client, ClientDirectory, buildDirectory);

        Assert.Equal($"/app/{BuildDirectory}", Assert.Single(client.Resource.Annotations.OfType<ContainerFilesSourceAnnotation>()).SourcePath);
    }

    [Theory]
    [MemberData(nameof(OutsideBuildDirectories))]
    public void ABuildDirectoryOutsideTheClientsIsRefused(string buildDirectory)
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject);

        var refusal = Assert.Throws<ArgumentException>(() => api.WithClient(Client, ClientDirectory, buildDirectory));

        Assert.Contains($"not \"{buildDirectory}\"", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToComposeOnlyTheServiceIsDeployed()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithDashboard(false);
            builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes().WithClient(Client, ClientDirectory, BuildDirectory);
        });

        var compose = files[ComposeFile];
        Assert.Contains($"\n  {Api}:\n", compose, StringComparison.Ordinal);
        Assert.DoesNotContain(Client, compose, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToContainerAppsOnlyTheServiceIsDeployed()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes().WithExternalHttpEndpoints().WithClient(Client, ClientDirectory, BuildDirectory);
        });

        Assert.Contains($"{Api}/{Api}.bicep", files.Keys);
        Assert.DoesNotContain(files, file => file.Key.Contains(Client, StringComparison.Ordinal) || file.Value.Contains(Client, StringComparison.Ordinal));
    }
}
