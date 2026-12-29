using System.Globalization;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes.Swarm;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides an extension method that limits the memory of a resource published to Docker Compose.</summary>
public static class ComposeMemoryBuilderExtensions
{
    /// <summary>
    /// Limits the memory that each container of the resource can use when it is published to Docker Compose. Otherwise,
    /// does nothing.
    /// </summary>
    /// <typeparam name="T">The resource's type, such as a .NET project or a container.</typeparam>
    /// <param name="resource">The resource.</param>
    /// <param name="mebibytes">The most memory a container can use, in mebibytes, such as <c>512</c>.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mebibytes"/> is not positive.</exception>
    /// <remarks>
    /// <para>
    /// Without a limit, a container can use all of the server's memory, and Linux then stops a process of its choosing,
    /// which can be another app's. With one, Linux stops a process of the container that passes its limit, and Docker
    /// restarts the container if its restart policy says so.
    /// </para>
    /// <para>
    /// The .NET garbage collector keeps its heap under three quarters of the limit. Set the limit well above what the
    /// container uses when it is busy, which <c>docker stats</c> shows.
    /// </para>
    /// <para>
    /// The limit covers <c>docker compose run</c> too, so it applies to a job that <c>PublishAsComposeJob</c> marks. A
    /// limit that the app host sets on the Compose service itself is kept.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> WithComposeMemoryLimit<T>(this IResourceBuilder<T> resource, int mebibytes)
        where T : IComputeResource
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(mebibytes);

        var builder = resource.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return resource;
        }

        // Decided when the app starts, because resources and bindings can be added after this call. A Compose
        // customization on a resource that is not published to Compose stops the publish.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(resource.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                // Added after the app host's own customizations, so it leaves a limit they set.
                resource.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((_, service) =>
                {
                    service.Deploy ??= new Deploy();
                    service.Deploy.Resources ??= new Resources();
                    service.Deploy.Resources.Limits ??= new ResourceSpec();
                    service.Deploy.Resources.Limits.Memory ??= string.Create(CultureInfo.InvariantCulture, $"{mebibytes}M");
                }));
            }

            return Task.CompletedTask;
        });

        return resource;
    }
}
