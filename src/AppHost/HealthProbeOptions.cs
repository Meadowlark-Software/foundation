namespace Meadowlark.Foundation.AppHost;

/// <summary>Represents options that override the defaults of <c>WithHealthProbes</c>.</summary>
public sealed record HealthProbeOptions
{
    /// <summary>
    /// Gets the port, from 1 to 65535, that the health endpoint listens on in the service's container when the app host
    /// publishes. The default is 8081.
    /// </summary>
    /// <remarks>
    /// The port must differ from the service's other ports; services may share it, because each container has its own
    /// network. When the app host runs, Aspire picks a free port instead.
    /// </remarks>
    public int PublishedPort { get; init; } = 8081;
}
