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
    /// Configures Docker to restart every long-running service of the Compose file after it exits or the server
    /// restarts, unless it was stopped manually.
    /// </summary>
    /// <param name="compose">The Compose environment.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// Sets <c>restart: unless-stopped</c> on every service that has no restart policy, except one that another service
    /// waits for with <c>service_completed_successfully</c>, such as a migration job. Any other service that runs once and
    /// exits must be marked with <c>PublishAsComposeJob</c>, or Docker starts it again forever. Docker does not restart a
    /// service that it marks unhealthy.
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

    /// <summary>
    /// Configures every service of the Compose file to log to the server's systemd journal, tagged with its container's
    /// name.
    /// </summary>
    /// <param name="compose">The Compose environment.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// Sets the <c>journald</c> logging driver on every service that has no logging configuration. The journal's
    /// <c>MaxRetentionSec</c> setting limits how long logs are kept. Read them with <c>docker compose logs</c> or
    /// <c>journalctl CONTAINER_TAG=&lt;container&gt;</c>.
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
