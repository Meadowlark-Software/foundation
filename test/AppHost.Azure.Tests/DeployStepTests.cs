using Aspire.Hosting;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

public sealed class DeployStepTests
{
    private const string Environment = "orders-env";
    private const string Api = "orders-api";
    private const string Import = "orders-import";
    private const string Client = "orders-client";
    private const string RunImport = $"run-{Import}";
    private const string CheckRevisions = $"check-revisions-{Environment}";

    private static readonly string ClientDirectory = Path.Combine(RepositoryRoot, "test", "AppHost.Tests", "TestClient");

    [Fact]
    public async Task DeployedTheJobRunsOnceItIsProvisionedAndTheDeployWaitsForIt()
    {
        var steps = await StepsAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var database = builder.AddAzureServiceDatabase("orders", Model.MigrationsProject);
            builder.AddDotnetProject(Import, Model.MigrationsProject)
                .WithServiceDatabase(database)
                .RunContainerAppJobOnDeploy()
                .PublishAsAzureContainerAppJob();
        });

        var run = Assert.Single(steps, step => step.Name == RunImport);
        var provision = Assert.Single(steps, step => step.Name == $"provision-{Import}-containerapp");
        Assert.Contains(provision.Name, run.DependsOnSteps);
        Assert.Contains(WellKnownPipelineSteps.Deploy, run.RequiredBySteps);
        Assert.Contains("migrate-orders", provision.DependsOnSteps);
    }

    [Fact]
    public async Task PublishedAScheduledJobCanAlsoRunOnDeploy()
    {
        var steps = await StepsAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Import, Model.MigrationsProject).PublishAsScheduledAzureContainerAppJob("*/15 * * * *").RunContainerAppJobOnDeploy();
        });

        Assert.Single(steps, step => step.Name == RunImport);
    }

    [Fact]
    public async Task PublishedAsAContainerAppTheResourceIsRefusedAsAJob()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        builder.AddDotnetProject(Api, Model.ApiProject).RunContainerAppJobOnDeploy();

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => Model.StartingAsync(builder));

        Assert.Contains($"'{Api}' is published as a container app", refusal.Message, StringComparison.Ordinal);
        Assert.Contains("Call PublishAsAzureContainerAppJob", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedElsewhereNothingRunsTheJob()
    {
        var steps = await StepsAsync(builder =>
        {
            builder.AddDockerComposeEnvironment("compose");
            builder.AddDotnetProject(Import, Model.MigrationsProject).RunContainerAppJobOnDeploy();
        });

        Assert.DoesNotContain(steps, step => step.Name == RunImport);
    }

    [Fact]
    public async Task DeployedTheRevisionsAreCheckedOnceEveryAppIsProvisionedAndTheDeployWaitsForThem()
    {
        var steps = await StepsAsync(builder =>
        {
            // The check is added before the apps, as an app host usually does.
            builder.AddAzureContainerAppEnvironment(Environment).WithRevisionCheck();
            builder.AddDotnetProject(Api, Model.ApiProject);
            builder.AddDotnetProject("orders-worker", Model.ApiProject);
            builder.AddDotnetProject(Import, Model.MigrationsProject).PublishAsAzureContainerAppJob();
        });

        var check = Assert.Single(steps, step => step.Name == CheckRevisions);
        Assert.Contains($"provision-{Api}-containerapp", check.DependsOnSteps);
        Assert.Contains("provision-orders-worker-containerapp", check.DependsOnSteps);
        Assert.DoesNotContain($"provision-{Import}-containerapp", check.DependsOnSteps);
        Assert.Contains(WellKnownPipelineSteps.Deploy, check.RequiredBySteps);
    }

    // The client used to be published as an app of its own, which exited at once, so the check failed the deployment.
    [Fact]
    public async Task AClientWithADockerfileOfItsOwnIsNotChecked()
    {
        var steps = await StepsAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment).WithRevisionCheck();
            builder
                .AddDotnetProject(Api, Model.ApiProject)
                .WithClient(Client, ClientDirectory, "dist", new ClientOptions { PublishDockerfile = "../../publish.Dockerfile" });
        });

        var check = Assert.Single(steps, step => step.Name == CheckRevisions);
        Assert.Contains($"provision-{Api}-containerapp", check.DependsOnSteps);
        Assert.DoesNotContain(check.DependsOnSteps, step => step.Contains(Client, StringComparison.Ordinal));
    }

    [Fact]
    public async Task OnlyTheEnvironmentsOwnAppsAreChecked()
    {
        var steps = await StepsAsync(builder =>
        {
            var checkedOne = builder.AddAzureContainerAppEnvironment(Environment).WithRevisionCheck();
            var other = builder.AddAzureContainerAppEnvironment("other-env");
            builder.AddDotnetProject(Api, Model.ApiProject).WithComputeEnvironment(checkedOne);
            builder.AddDotnetProject("other-api", Model.ApiProject).WithComputeEnvironment(other);
        });

        var check = Assert.Single(steps, step => step.Name == CheckRevisions);
        Assert.Contains($"provision-{Api}-containerapp", check.DependsOnSteps);
        Assert.DoesNotContain("provision-other-api-containerapp", check.DependsOnSteps);
    }

    [Fact]
    public async Task WithoutTheCheckNoStepLooksAtRevisions()
    {
        var steps = await StepsAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject);
        });

        Assert.DoesNotContain(steps, step => step.Name.StartsWith("check-revisions", StringComparison.Ordinal));
    }

    private static async Task<IReadOnlyList<PipelineStep>> StepsAsync(Action<IDistributedApplicationBuilder> model)
    {
        IReadOnlyList<PipelineStep> steps = [];
        await Model.PublishAsync(builder =>
        {
            model(builder);
            builder.Pipeline.AddPipelineConfiguration(context =>
            {
                steps = context.Steps.ToList();
                return Task.CompletedTask;
            });
        });
        return steps;
    }
}
