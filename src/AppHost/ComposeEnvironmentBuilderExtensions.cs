using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that set defaults for every service of a Docker Compose file run on a server.</summary>
public static class ComposeEnvironmentBuilderExtensions
{
    internal const string CompletedCondition = "service_completed_successfully";
    internal const string JournaldDriver = "journald";

    /// <summary>
    /// Has Docker start every long-running service of the Compose file again after it exits or the server restarts, until
    /// it is stopped by hand.
    /// </summary>
    /// <param name="compose">The Compose environment.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// Sets <c>restart: unless-stopped</c> on every service that sets no restart policy of its own, except one another
    /// service waits for with <c>service_completed_successfully</c>, such as a migration job, which is meant to exit. A
    /// service Docker marks unhealthy is not restarted.
    /// </remarks>
    public static IResourceBuilder<DockerComposeEnvironmentResource> WithServicesRestartedUnlessStopped(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose) =>
        compose.ConfigureComposeFile(file =>
        {
            var jobs = file.Services.Values
                .SelectMany(service => service.DependsOn)
                .Where(dependency => dependency.Value.Condition == CompletedCondition)
                .Select(dependency => dependency.Key)
                .ToHashSet(StringComparer.Ordinal);

            foreach (var (name, service) in file.Services)
            {
                if (!jobs.Contains(name))
                {
                    service.Restart ??= ComposeProxyBuilderExtensions.UnlessStopped;
                }
            }
        });

    /// <summary>Has every service of the Compose file log to the server's systemd journal, tagged with its container's name.</summary>
    /// <param name="compose">The Compose environment.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// Sets the <c>journald</c> logging driver on every service that sets no logging of its own. The journal keeps logs as
    /// long as its <c>MaxRetentionSec</c> says, where Docker's default log files are trimmed by size, not age; read them
    /// with <c>docker compose logs</c> or <c>journalctl CONTAINER_TAG=&lt;container&gt;</c>.
    /// </remarks>
    public static IResourceBuilder<DockerComposeEnvironmentResource> WithJournaldLogging(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose) =>
        compose.ConfigureComposeFile(file =>
        {
            foreach (var service in file.Services.Values)
            {
                service.Logging ??= new Logging { Driver = JournaldDriver, Options = { ["tag"] = "{{.Name}}" } };
            }
        });
}
