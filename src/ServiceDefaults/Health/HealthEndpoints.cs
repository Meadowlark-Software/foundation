namespace Meadowlark.Foundation.ServiceDefaults.Health;

/// <summary>Where the hosting platform asks whether a process is alive and ready, and which checks each answer runs.</summary>
/// <remarks>Static because it holds only constants.</remarks>
public static class HealthEndpoints
{
    /// <summary>Whether the process still answers at all; a failure here has the platform restart it.</summary>
    public const string LivePath = "/health/live";

    /// <summary>Whether the process can do its work, which needs its connections; a failure here takes it out of rotation.</summary>
    public const string ReadyPath = "/health/ready";

    /// <summary>
    /// The tag of the checks <see cref="LivePath"/> runs: the process's own, never a connection, so an outage elsewhere
    /// does not restart it.
    /// </summary>
    public const string LiveTag = "live";
}
