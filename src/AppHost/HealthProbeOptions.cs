namespace Meadowlark.Foundation.AppHost;

/// <summary>Where a service's health probes depart from what <c>WithHealthProbes</c> gives by default.</summary>
public sealed record HealthProbeOptions
{
    /// <summary>
    /// The port the health endpoint listens on inside the service's container once published, 8081 by default, from 1 to
    /// 65535. Each container has its own network, so services may share it; it must differ from the service's other
    /// ports. Run here, Aspire picks a free port instead, as the services share this machine's network.
    /// </summary>
    public int PublishedPort { get; init; } = 8081;
}
