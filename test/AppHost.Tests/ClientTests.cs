using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ClientTests
{
    private const string Api = "orders-api";
    private const string Client = "orders-client";
    private const string BuildDirectory = "dist/orders-app/browser";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";
    private const int DevServerPort = 4200;
    private const string ServiceSetting = "ORDERS_SERVICE_SETTING";
    private const string ClientSetting = "ORDERS_CLIENT_SETTING";

    // A client of its own, with a package.json, as the template's app host directory has none beside it.
    private static readonly string ClientDirectory = Path.Combine(RepositoryRoot, "test", "AppHost.Tests", "TestClient");

    public static TheoryData<string> OutsideBuildDirectories => ["", "/", "/app/dist", "../dist", "dist/../../secrets", "./dist"];

    [Fact]
    public void RunTheClientIsItsDevelopmentServerStartedAfterTheService()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        api.WithClient(Client, ClientDirectory, BuildDirectory);

        var client = ClientOf(builder);
        Assert.Equal(Client, client.Name);
        Assert.Equal("start", Assert.Single(client.Annotations.OfType<JavaScriptRunScriptAnnotation>()).ScriptName);
        Assert.Contains(Model.Waits(client), wait => wait.Resource == api.Resource);
        var endpoint = Assert.Single(client.Annotations.OfType<EndpointAnnotation>());
        Assert.Equal("http", endpoint.UriScheme);
        Assert.True(endpoint.IsExternal);
        Assert.Null(endpoint.Port);
        Assert.Empty(api.Resource.Annotations.OfType<ContainerFilesDestinationAnnotation>());
    }

    [Fact]
    public async Task RunTheClientIsToldItsPortAndTheServicesAddressToPassTheApisPathsOn()
    {
        var builder = Model.CreateBuilder();
        builder.AddDotnetProject(Api, Model.ApiProject).WithClient(Client, ClientDirectory, BuildDirectory);

        var environment = await Model.EnvironmentAsync(ClientOf(builder));

        Assert.Contains(ClientBuilderExtensions.PortVariable, environment.Keys);
        Assert.Contains(environment, variable => variable.Key.StartsWith($"services__{Api}__http__", StringComparison.Ordinal));
    }

    [Fact]
    public void RunTheOptionsGiveTheScriptAndTheDevelopmentPort()
    {
        var builder = Model.CreateBuilder();

        builder
            .AddDotnetProject(Api, Model.ApiProject)
            .WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { RunScript = "dev", DevServerPort = DevServerPort });

        var client = ClientOf(builder);
        Assert.Equal("dev", Assert.Single(client.Annotations.OfType<JavaScriptRunScriptAnnotation>()).ScriptName);
        Assert.Equal(DevServerPort, Assert.Single(client.Annotations.OfType<EndpointAnnotation>()).Port);
    }

    [Fact]
    public async Task RunTheClientsSettingsGoToTheClientAndThoseChainedAfterItToTheService()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        var returned = api
            .WithClient(Client, ClientDirectory, BuildDirectory, configureClient: client => client.WithEnvironment(ClientSetting, "client"))
            .WithEnvironment(ServiceSetting, "service");

        Assert.Same(api.Resource, returned.Resource);
        var clientEnvironment = await Model.EnvironmentAsync(ClientOf(builder));
        Assert.Contains(ClientSetting, clientEnvironment.Keys);
        Assert.DoesNotContain(ServiceSetting, clientEnvironment.Keys);
        var serviceEnvironment = await Model.EnvironmentAsync(api.Resource);
        Assert.Contains(ServiceSetting, serviceEnvironment.Keys);
        Assert.DoesNotContain(ClientSetting, serviceEnvironment.Keys);
    }

    [Fact]
    public void RunADevelopmentServerThatNeedsNothingFromTheServiceStartsBesideIt()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        api.WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { WaitsForService = false });

        var client = ClientOf(builder);
        Assert.DoesNotContain(Model.Waits(client), wait => wait.Resource == api.Resource);
        Assert.Contains(client.Annotations.OfType<ResourceRelationshipAnnotation>(), relationship => relationship.Resource == api.Resource);
    }

    [Fact]
    public void PublishedTheBuildIsCopiedIntoTheServicesImageAsItsWebRoot()
    {
        var builder = Model.CreatePublishBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);

        api.WithClient(Client, ClientDirectory, BuildDirectory);

        var copy = Assert.Single(api.Resource.Annotations.OfType<ContainerFilesDestinationAnnotation>());
        var client = copy.Source;
        Assert.Equal(Client, client.Name);
        Assert.Equal("./wwwroot", copy.DestinationPath);
        Assert.Equal($"/app/{BuildDirectory}", Assert.Single(client.Annotations.OfType<ContainerFilesSourceAnnotation>()).SourcePath);
        Assert.Empty(client.Annotations.OfType<EndpointAnnotation>());
    }

    [Fact]
    public void PublishedADockerfileOfTheClientsOwnBuildsItFromTheDirectoryGiven()
    {
        var builder = Model.CreatePublishBuilder();

        var api = builder
            .AddDotnetProject(Api, Model.ApiProject)
            .WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { PublishDockerfile = "../../publish.Dockerfile", PublishContext = "../.." });

        var build = Assert.Single(PublishedClientOf(api).Annotations.OfType<DockerfileBuildAnnotation>());
        Assert.Equal(Path.GetFullPath("../..", builder.AppHostDirectory), build.ContextPath);
        Assert.Equal(Path.GetFullPath("../../publish.Dockerfile", builder.AppHostDirectory), build.DockerfilePath);
    }

    [Theory]
    [InlineData("dist\\orders-app\\browser")]
    [InlineData("dist/orders-app/browser/")]
    public void PublishedABuildDirectoryIsReadWithEitherSlash(string buildDirectory)
    {
        var builder = Model.CreatePublishBuilder();

        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithClient(Client, ClientDirectory, buildDirectory);

        Assert.Equal($"/app/{BuildDirectory}", Assert.Single(PublishedClientOf(api).Annotations.OfType<ContainerFilesSourceAnnotation>()).SourcePath);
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

    // WithClient once returned the client's builder, so a setting chained after it went to the client, which is not
    // deployed, and the published service started without it or refused to start.
    [Fact]
    public async Task PublishedASettingChainedAfterTheClientReachesTheService()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithDashboard(false);
            builder
                .AddDotnetProject(Api, Model.ApiProject)
                .WithClient(Client, ClientDirectory, BuildDirectory, configureClient: client => client.WithEnvironment(ClientSetting, "client"))
                .WithEnvironment(ServiceSetting, "service");
        });

        var compose = files[ComposeFile];
        Assert.Contains($"{ServiceSetting}: \"service\"", compose, StringComparison.Ordinal);
        Assert.DoesNotContain(ClientSetting, compose, StringComparison.Ordinal);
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

    private static JavaScriptAppResource ClientOf(IDistributedApplicationBuilder builder) =>
        Assert.Single(builder.Resources.OfType<JavaScriptAppResource>());

    // Published, Aspire puts a container in the client's place in the model, so the client is read from what the service copies.
    private static IResource PublishedClientOf(IResourceBuilder<DotnetProjectResource> service) =>
        Assert.Single(service.Resource.Annotations.OfType<ContainerFilesDestinationAnnotation>()).Source;
}
