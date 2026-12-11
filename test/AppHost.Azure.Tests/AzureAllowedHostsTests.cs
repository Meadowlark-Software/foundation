using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

/// <summary>What <c>WithAzureAllowedHosts</c> gives a service, read from the files Aspire's Container Apps publisher writes.</summary>
public sealed class AzureAllowedHostsTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string ApiBicep = $"{Api}/{Api}.bicep";
    private const string CustomDomain = "orders.example.com";
    private const string SiteHostParameter = "site-host";

    // The environment's domain, as Aspire passes it from the environment's Bicep to each container app's.
    private const string Domain = "${orders_env_outputs_azure_container_apps_environment_default_domain}";

    [Fact]
    public async Task PublishedAnExternalServiceAnswersForTheNameAzureGivesIt()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithExternalHttpEndpoints().WithAzureAllowedHosts();
        });

        Assert.Contains($"name:'AllowedHosts'value:'{Api}.{Domain}'", Squeezed(files[ApiBicep]), StringComparison.Ordinal);
        Assert.Contains("output AZURE_CONTAINER_APPS_ENVIRONMENT_DEFAULT_DOMAIN string = orders_env.properties.defaultDomain", files[$"{Environment}/{Environment}.bicep"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedAnInternalServiceAnswersForTheNameOtherAppsInTheEnvironmentUse()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithAzureAllowedHosts();
        });

        Assert.Contains($"name:'AllowedHosts'value:'{Api}.internal.{Domain}'", Squeezed(files[ApiBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedTheOtherHostsFollowAzuresSeparatedBySemicolons()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var siteHost = builder.AddParameter(SiteHostParameter);
            builder
                .AddDotnetProject(Api, Model.ApiProject)
                .WithExternalHttpEndpoints()
                .WithAzureAllowedHosts(ReferenceExpression.Create($"{siteHost}"), ReferenceExpression.Create($"{CustomDomain}"));
        });

        // Aspire writes Azure's name as an interpolation of its own inside the value, which Bicep allows.
        Assert.Contains($"name:'AllowedHosts'value:'${{'{Api}.{Domain}'}};${{site_host_value}};{CustomDomain}'", Squeezed(files[ApiBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedWithHealthProbesTheServiceStillAnswersForItsOwnEndpointsName()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithHealthProbes().WithExternalHttpEndpoints().WithAzureAllowedHosts();
        });

        Assert.Contains($"name:'AllowedHosts'value:'{Api}.{Domain}'", Squeezed(files[ApiBicep]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToComposeBesideContainerAppsTheServiceIsLeftAlone()
    {
        var files = await Model.PublishAsync(builder =>
        {
            var containerApps = builder.AddAzureContainerAppEnvironment(Environment);
            var compose = builder.AddDockerComposeEnvironment("orders-compose");
            builder.AddDotnetProject(Api, Model.ApiProject).WithComputeEnvironment(containerApps).WithAzureAllowedHosts();
            builder.AddDotnetProject("orders-worker", Model.ApiProject).WithComputeEnvironment(compose).WithAzureAllowedHosts();
        });

        Assert.Contains("AllowedHosts", files[ApiBicep], StringComparison.Ordinal);
        Assert.DoesNotContain("AllowedHosts", files["orders-compose/docker-compose.yaml"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedAServiceWithNoHttpEndpointIsRefusedNamingTheEndpointsItHas()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        var api = builder.AddContainer(Api, "orders-api-image").WithEndpoint(targetPort: 5000, name: "tcp").WithAzureAllowedHosts();

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => Model.EnvironmentAsync(api.Resource));

        Assert.Contains($"'{Api}' has the endpoints ['tcp']; expected an 'http' endpoint", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunHereNothingChanges()
    {
        var builder = Model.CreateBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);

        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithExternalHttpEndpoints().WithAzureAllowedHosts(ReferenceExpression.Create($"{CustomDomain}"));

        Assert.DoesNotContain("AllowedHosts", (await Model.EnvironmentAsync(api.Resource)).Keys);
    }

    // Bicep with no whitespace, so an assertion reads across lines without depending on the indentation.
    private static string Squeezed(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
}
