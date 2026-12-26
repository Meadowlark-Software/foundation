using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Aspire.Hosting.JavaScript;
using Aspire.Hosting.Pipelines;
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

    // A separate client with a package.json, because the template's app host directory has none beside it.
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

        Assert.Contains($"'{buildDirectory}' is not a directory inside the client's directory", refusal.Message, StringComparison.Ordinal);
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

    // A setting that went to the client would be lost, because the client is not deployed.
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

    // The client used to be published as an app of its own, which exited at once, because its image only holds files.
    [Fact]
    public async Task PublishedToContainerAppsAClientWithADockerfileOfItsOwnIsNotDeployed()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            AddServiceWithClientDockerfile(builder);
        });

        Assert.Contains($"{Api}/{Api}.bicep", files.Keys);
        Assert.DoesNotContain(files, file => file.Key.Contains(Client, StringComparison.Ordinal) || file.Value.Contains(Client, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishedToComposeAClientWithADockerfileOfItsOwnIsNotDeployed()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithDashboard(false);
            AddServiceWithClientDockerfile(builder);
        });

        var compose = files[ComposeFile];
        Assert.Contains($"\n  {Api}:\n", compose, StringComparison.Ordinal);
        Assert.DoesNotContain(Client, compose, StringComparison.Ordinal);
    }

    // The service's image copies the client's files from the client's image, so that image must be built first.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublishedTheServicesImageIsBuiltAfterTheImageOfAClientWithADockerfileOfItsOwn(bool toContainerApps)
    {
        IReadOnlyList<PipelineStep> steps = [];
        IResource? copied = null;
        await Model.PublishAsync(builder =>
        {
            if (toContainerApps)
            {
                builder.AddAzureContainerAppEnvironment(Environment);
            }
            else
            {
                builder.AddDockerComposeEnvironment(Environment).WithDashboard(false);
            }

            copied = PublishedClientOf(AddServiceWithClientDockerfile(builder));
            builder.Pipeline.AddPipelineConfiguration(context =>
            {
                steps = context.Steps.ToList();
                return Task.CompletedTask;
            });
        });

        Assert.Equal(Client, copied?.Name);
        var buildClient = Assert.Single(steps, step => step.Name == $"build-{Client}");
        var buildService = Assert.Single(steps, step => step.Name == $"build-{Api}");
        Assert.Contains(buildClient.Name, buildService.DependsOnSteps);
        Assert.DoesNotContain(steps, step => step.Name == $"push-{Client}");
    }

    private static IResourceBuilder<DotnetProjectResource> AddServiceWithClientDockerfile(IDistributedApplicationBuilder builder) =>
        builder
            .AddDotnetProject(Api, Model.ApiProject)
            .WithHealthProbes()
            .WithExternalHttpEndpoints()
            .WithClient(Client, ClientDirectory, BuildDirectory, new ClientOptions { PublishDockerfile = "../../publish.Dockerfile" });

    private static JavaScriptAppResource ClientOf(IDistributedApplicationBuilder builder) =>
        Assert.Single(builder.Resources.OfType<JavaScriptAppResource>());

    // When publishing, Aspire replaces the client in the model with a container, so this reads the client from what the
    // service copies.
    private static IResource PublishedClientOf(IResourceBuilder<DotnetProjectResource> service) =>
        Assert.Single(service.Resource.Annotations.OfType<ContainerFilesDestinationAnnotation>()).Source;
}
