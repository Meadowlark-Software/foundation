using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Aspire.Hosting.Pipelines;
using Microsoft.Extensions.DependencyInjection;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because it holds only extension methods and pure functions of the pipeline and the model.

/// <summary>Provides what the deploy steps for container apps and jobs share.</summary>
internal static class ContainerAppPipeline
{
    // The tag Aspire gives each step that provisions a resource's Bicep, including its container app.
    private const string ProvisionTag = "provision-infra";

    // The output of the environment's Bicep that holds its resource ID, which Aspire passes to every container app.
    private const string EnvironmentIdOutput = "AZURE_CONTAINER_APPS_ENVIRONMENT_ID";

    /// <summary>
    /// Adds a deploy step that runs a Container Apps job once it is provisioned and waits for it to succeed, unless the
    /// job is published to another kind of environment.
    /// </summary>
    public static IResourceBuilder<T> WithJobStep<T>(this IResourceBuilder<T> job, string name, string description)
        where T : IResource =>
        job
            .WithPipelineStepFactory(context => PublishTarget.EnvironmentOf(job.Resource, context.PipelineContext.Model.Resources) is null or AzureContainerAppEnvironmentResource
                ? [
                    new PipelineStep
                    {
                        Name = name,
                        Description = description,
                        Action = step => RunJobAsync(step, job.Resource),
                        Resource = context.Resource,
                        RequiredBySteps = [WellKnownPipelineSteps.Deploy],
                    },
                ]
                : Array.Empty<PipelineStep>())
            .WithPipelineConfiguration(context =>
            {
                if (context.Steps.SingleOrDefault(step => step.Name == name) is { } run && ProvisionStepOf(context, job.Resource) is { } provision)
                {
                    run.DependsOn(provision);
                }
            });

    /// <summary>Finds the step that provisions a resource's container app or job.</summary>
    /// <returns>
    /// The step, or <see langword="null"/> if the resource has no deployment target yet. Aspire builds the pipeline once
    /// before the Container Apps environment gives the resources their targets, and again after.
    /// </returns>
    public static PipelineStep? ProvisionStepOf(PipelineConfigurationContext context, IResource resource)
    {
        // Found by its target, so as not to depend on Aspire's step names.
        if (resource.Annotations.OfType<DeploymentTargetAnnotation>().LastOrDefault()?.DeploymentTarget is not { } target)
        {
            return null;
        }

        return context.GetSteps(target, ProvisionTag).SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"The deployment pipeline has no '{ProvisionTag}' step for '{target.Name}'; expected the one that provisions its container app.");
    }

    /// <summary>Gets the container apps published to an environment, without its jobs.</summary>
    public static IReadOnlyList<IResource> AppsOf(AzureContainerAppEnvironmentResource environment, IReadOnlyCollection<IResource> resources) =>
        [.. resources.Where(resource =>
            resource.Annotations.OfType<DeploymentTargetAnnotation>().Any()
            && !IsJob(resource)
            && ReferenceEquals(PublishTarget.EnvironmentOf(resource, resources), environment))];

    /// <summary>Determines whether a resource is published as a Container Apps job, started by hand or on a schedule.</summary>
    public static bool IsJob(IResource resource) => resource.Annotations.OfType<AzureContainerAppJobCustomizationAnnotation>().Any();

    /// <summary>Gets the ID of the resource group that an environment, its apps, and its jobs are deployed to.</summary>
    public static async Task<string> ResourceGroupIdAsync(AzureContainerAppEnvironmentResource environment, CancellationToken cancellationToken)
    {
        var environmentId = await new BicepOutputReference(EnvironmentIdOutput, environment).GetValueAsync(cancellationToken)
            ?? throw new InvalidOperationException($"The environment '{environment.Name}' has no ID yet; expected it to be provisioned.");
        var providers = environmentId.IndexOf("/providers/", StringComparison.OrdinalIgnoreCase);
        return providers < 0
            ? throw new InvalidOperationException($"The environment's ID is '{environmentId}'; expected '/subscriptions/…/resourceGroups/…/providers/…'.")
            : environmentId[..providers];
    }

    private static async Task RunJobAsync(PipelineStepContext step, IResource job)
    {
        var environment = PublishTarget.EnvironmentOf(job, step.Model.Resources) as AzureContainerAppEnvironmentResource
            ?? throw new InvalidOperationException($"'{job.Name}' is not published to an Azure Container Apps environment, which running it as a job requires.");
        var resourceGroup = await ResourceGroupIdAsync(environment, step.CancellationToken);
        await step.Services.GetRequiredService<IContainerAppJobRunner>()
            .RunAsync($"{resourceGroup}/providers/Microsoft.App/jobs/{job.Name}", step.CancellationToken);
    }
}
