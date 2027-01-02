using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ComposeNodes;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that change a resource only when it is published to Docker Compose.</summary>
internal static class ComposePublishing
{
    /// <summary>Determines whether a resource is published to a Docker Compose environment.</summary>
    /// <param name="resource">The resource to find the environment of.</param>
    /// <param name="resources">The app host's resources.</param>
    /// <returns>
    /// <see langword="true"/> if the resource is bound to a Compose environment with <c>WithComputeEnvironment</c>, or is bound
    /// to none and the app host's only compute environment is one; otherwise, <see langword="false"/>.
    /// </returns>
    /// <remarks>Ask once the app starts or later, because resources and bindings can be added until then.</remarks>
    public static bool IsPublishedToCompose(this IResource resource, IEnumerable<IResource> resources) =>
        (resource.GetComputeEnvironment()
            ?? (resources.OfType<IComputeEnvironmentResource>().Take(2).ToList() is [var only] ? only : null)) is DockerComposeEnvironmentResource;

    /// <summary>Runs an action when the app host starts to publish, if it publishes the resource to Docker Compose.</summary>
    /// <remarks>The publisher has not read the model yet, nor asked for its parameters, so the action can add to it.</remarks>
    public static IResourceBuilder<T> OnPublishToCompose<T>(this IResourceBuilder<T> resource, Action action)
        where T : IResource
    {
        var builder = resource.ApplicationBuilder;
        if (builder.ExecutionContext.IsPublishMode)
        {
            builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
            {
                if (resource.Resource.IsPublishedToCompose(started.Model.Resources))
                {
                    action();
                }

                return Task.CompletedTask;
            });
        }

        return resource;
    }

    /// <summary>Changes the resource's Compose service, if the app host publishes the resource to Docker Compose.</summary>
    /// <remarks>
    /// Runs after the app host's own customizations, so it can leave what they set. Aspire stops the publish if a resource that
    /// is not published to Compose has a customization, so it is added only to one that is.
    /// </remarks>
    public static IResourceBuilder<T> CustomizeOnCompose<T>(this IResourceBuilder<T> resource, Action<Service> customize)
        where T : IResource =>
        resource.OnPublishToCompose(() =>
            resource.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((_, service) => customize(service))));
}
