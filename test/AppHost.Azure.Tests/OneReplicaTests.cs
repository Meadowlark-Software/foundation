using Aspire.Hosting;
using Azure.Provisioning.AppContainers;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

public sealed class OneReplicaTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string ApiBicep = $"{Api}/{Api}.bicep";

    [Theory]
    [InlineData(false, "minReplicas:1")]
    [InlineData(true, "minReplicas:0")]
    public async Task PublishedToContainerAppsTheServiceRunsAsOneReplicaAtMost(bool stopWhenIdle, string fewest)
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).PublishAsOneContainerAppReplica(stopWhenIdle);
        });

        var api = Squeezed(files[ApiBicep]);
        Assert.Contains(fewest, api, StringComparison.Ordinal);
        Assert.Contains("maxReplicas:1", api, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheScaleIsSetBesideTheAppsOwnCustomization()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject)
                .PublishAsAzureContainerApp((_, app) => app.Template.Scale.Rules.Add(new ContainerAppScaleRule { Name = "own-rule" }))
                .PublishAsOneContainerAppReplica();
        });

        var api = Squeezed(files[ApiBicep]);
        Assert.Contains("maxReplicas:1", api, StringComparison.Ordinal);
        Assert.Contains("name:'own-rule'", api, StringComparison.Ordinal);
    }

    [Fact]
    public void RunHereItChangesNothing()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishAsOneContainerAppReplica();

        Assert.Empty(api.Resource.Annotations.OfType<Aspire.Hosting.Azure.AzureContainerAppCustomizationAnnotation>());
    }
}
