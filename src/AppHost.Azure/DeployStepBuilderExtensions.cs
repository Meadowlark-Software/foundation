using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure.AppContainers;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.Azure.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>
/// Provides extension methods that add steps to <c>aspire deploy</c> for Azure Container Apps: running a job, and checking
/// that the new revisions started.
/// </summary>
public static class DeployStepBuilderExtensions
{
    /// <summary>
    /// Runs a Container Apps job each time <c>aspire deploy</c> deploys it, and fails the deployment if the job does not
    /// succeed. When the app host runs, or publishes the job elsewhere, does nothing.
    /// </summary>
    /// <typeparam name="T">The job's resource type, such as a .NET project.</typeparam>
    /// <param name="job">
    /// The job, which <c>PublishAsAzureContainerAppJob</c> or <c>PublishAsScheduledAzureContainerAppJob</c> publishes.
    /// </param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// The job must be safe to run again, because it runs on every deployment, such as an import that adds only what is
    /// missing. The migration job that <c>AddAzureServiceDatabase</c> adds already runs.
    /// </para>
    /// <para>
    /// The step, <c>run-&lt;name&gt;</c>, runs after the job is provisioned and waits up to 35 minutes. For a job that
    /// <c>WithServiceDatabase</c> connects, that is after the migrations. Other services do not wait for it, so they may
    /// already be updated when it fails. The identity that <c>aspire deploy</c> signs in with needs permission to start
    /// jobs in the resource group, which the Contributor role gives.
    /// </para>
    /// <para>
    /// The app host throws <see cref="InvalidOperationException"/> as it starts publishing if the resource is not published
    /// as a job.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> RunContainerAppJobOnDeploy<T>(this IResourceBuilder<T> job)
        where T : IComputeResource
    {
        var builder = job.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return job;
        }

        // Checked as the app starts, because the resource can be published as a job after this call.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
            PublishTarget.EnvironmentOf(job.Resource, started.Model.Resources) is AzureContainerAppEnvironmentResource && !ContainerAppPipeline.IsJob(job.Resource)
                ? throw new InvalidOperationException(
                    $"'{job.Resource.Name}' is published as a container app; RunContainerAppJobOnDeploy expected a job. Call PublishAsAzureContainerAppJob on it.")
                : Task.CompletedTask);

        builder.Services.AddAppHostAzureServices();
        return job.WithJobStep($"run-{job.Resource.Name}", $"Runs the job {job.Resource.Name} and waits for it to succeed.");
    }

    /// <summary>
    /// Fails <c>aspire deploy</c> if a container app in the environment does not start its new revision. When the app host
    /// runs, does nothing.
    /// </summary>
    /// <param name="environment">The Container Apps environment.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// <para>
    /// Without it, a deployment succeeds once Azure has accepted the new revisions. If one then refuses to start, such as
    /// for a missing setting, the old revision keeps serving and nothing reports it.
    /// </para>
    /// <para>
    /// The step, <c>check-revisions-&lt;name&gt;</c>, runs after every app in the environment is provisioned, and waits up
    /// to 10 minutes for each app's newest revision to be ready. It fails at once if Azure reports that a revision failed.
    /// It does not roll back: apps whose new revision started keep it. Jobs have no revisions and are not checked.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<AzureContainerAppEnvironmentResource> WithRevisionCheck(
        this IResourceBuilder<AzureContainerAppEnvironmentResource> environment)
    {
        var builder = environment.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return environment;
        }

        builder.Services.AddAppHostAzureServices();
        var name = $"check-revisions-{environment.Resource.Name}";
        return environment
            .WithPipelineStepFactory(context => new PipelineStep
            {
                Name = name,
                Description = $"Waits for the new revision of every container app in {environment.Resource.Name} to start.",
                Action = step => CheckRevisionsAsync(step, environment.Resource),
                Resource = context.Resource,
                RequiredBySteps = [WellKnownPipelineSteps.Deploy],
            })
            .WithPipelineConfiguration(context =>
            {
                var check = context.Steps.Single(step => step.Name == name);
                foreach (var app in ContainerAppPipeline.AppsOf(environment.Resource, [.. context.Model.Resources]))
                {
                    if (ContainerAppPipeline.ProvisionStepOf(context, app) is { } provision)
                    {
                        check.DependsOn(provision);
                    }
                }
            });
    }

    private static async Task CheckRevisionsAsync(PipelineStepContext step, AzureContainerAppEnvironmentResource environment)
    {
        var resourceGroup = await ContainerAppPipeline.ResourceGroupIdAsync(environment, step.CancellationToken);
        var apps = ContainerAppPipeline.AppsOf(environment, [.. step.Model.Resources]);
        await step.Services.GetRequiredService<IContainerAppRevisions>().WaitUntilReadyAsync(
            [.. apps.Select(app => $"{resourceGroup}/providers/Microsoft.App/containerApps/{app.Name}")], step.CancellationToken);
    }
}
