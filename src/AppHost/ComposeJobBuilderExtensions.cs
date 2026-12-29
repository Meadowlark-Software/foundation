using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides an extension method that publishes a resource to Docker Compose as a job, which runs once and exits.</summary>
public static class ComposeJobBuilderExtensions
{
    internal const string NeverRestart = "no";
    internal const string OnRequestProfile = "on-request";

    /// <summary>
    /// Configures the resource, when it is published to Docker Compose, as a job that runs once each time it is started
    /// and is not restarted when it exits or fails. Otherwise, does nothing.
    /// </summary>
    /// <typeparam name="T">The job's resource type, such as a .NET project.</typeparam>
    /// <param name="job">The job, which exits when its work is done.</param>
    /// <param name="start">What starts the job.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is not a defined value.</exception>
    /// <remarks>
    /// <para>
    /// Sets <c>restart: "no"</c>, which <c>WithServicesRestartedUnlessStopped</c> keeps. A restart policy that the app
    /// host sets is kept too. The migration job that <c>AddServiceDatabase</c> adds needs no call, because the services
    /// wait for it to complete.
    /// </para>
    /// <para>
    /// A job that starts <see cref="ComposeJobStart.OnDeploy"/> must be safe to run again, because every
    /// <c>docker compose up</c> runs it. <c>up</c> does not report its failure, unless a service waits for it to complete.
    /// <c>docker compose wait &lt;job&gt;</c>, called next, waits for the job and exits with its exit code.
    /// <c>docker compose up --wait</c> fails even when the job succeeds, because the job does not keep running.
    /// </para>
    /// <para>
    /// A job that starts <see cref="ComposeJobStart.OnRequest"/> is in the Compose profile <c>on-request</c>, so
    /// <c>up</c> leaves it alone. <c>docker compose run --rm --no-deps &lt;job&gt;</c> runs it and exits with its exit code.
    /// Without <c>--no-deps</c>, each run also runs the migration job again. No other service can wait for the job:
    /// Compose refuses a file in which one does. No container keeps the job's image in use between runs, so
    /// <c>docker image prune --all</c> deletes it, and the next run fails unless a registry holds the image.
    /// </para>
    /// <para>
    /// Compose has no scheduler, and does not stop two runs from overlapping. A schedule on the server does both, such as
    /// a cron entry that starts the job with <c>flock --nonblock</c>, which skips a run while the last one continues.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<T> PublishAsComposeJob<T>(this IResourceBuilder<T> job, ComposeJobStart start)
        where T : IComputeResource
    {
        if (!Enum.IsDefined(start))
        {
            throw new ArgumentOutOfRangeException(
                nameof(start), start, $"The job's start is '{start}'; expected {nameof(ComposeJobStart.OnDeploy)} or {nameof(ComposeJobStart.OnRequest)}.");
        }

        var builder = job.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return job;
        }

        // Decided when the app starts, because resources and bindings can be added after this call. A Compose
        // customization on a resource that is not published to Compose stops the publish.
        builder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            if (PublishTarget.EnvironmentOf(job.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                // Added after the app host's own customizations, so it leaves a restart policy they set.
                job.WithAnnotation(new DockerComposeServiceCustomizationAnnotation((_, service) =>
                {
                    service.Restart ??= NeverRestart;
                    if (start == ComposeJobStart.OnRequest)
                    {
                        service.Profiles.Add(OnRequestProfile);
                    }
                }));
            }

            return Task.CompletedTask;
        });

        return job;
    }
}
