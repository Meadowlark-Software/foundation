namespace Meadowlark.Foundation.ServiceDefaults.Health;

// Static because it holds only constants.

/// <summary>Provides the paths and tags of the liveness and readiness probes.</summary>
/// <remarks>
/// Each probe answers with a status code and the word Healthy, Degraded, or Unhealthy, never with what failed. The health
/// server answers any other path with 404.
/// </remarks>
public static class HealthEndpoints
{
    /// <summary>The path of the liveness probe. A failure makes the platform restart the process.</summary>
    public const string LivePath = "/health/live";

    /// <summary>
    /// The path of the readiness probe, which runs every check except those tagged <see cref="NotForReadinessTag"/>. A
    /// failure takes the process out of rotation.
    /// </summary>
    public const string ReadyPath = "/health/ready";

    /// <summary>The tag of the checks <see cref="LivePath"/> runs.</summary>
    /// <remarks>Do not use it for a check of a connection, or an outage elsewhere restarts the process.</remarks>
    public const string LiveTag = "live";

    /// <summary>
    /// The tag of the checks <see cref="ReadyPath"/> excludes, for connections the service can work without.
    /// </summary>
    /// <remarks>
    /// To tag a check that another package registers, use
    /// <see cref="DependencyInjection.HealthChecksBuilderExtensions.ExcludeFromReadiness"/>.
    /// </remarks>
    public const string NotForReadinessTag = "not-for-readiness";
}
