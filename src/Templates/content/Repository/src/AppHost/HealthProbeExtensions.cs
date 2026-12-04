using Aspire.Hosting.Dotnet;

namespace Meadowlark.Starling.AppHost;

/// <summary>Gives a project the health port the service defaults serve its probes on.</summary>
/// <remarks>Static because extension methods must be.</remarks>
internal static class HealthProbeExtensions
{
    private const string EndpointName = "health";

    /// <summary>
    /// Gives the project a health port, as <c>Health__Port</c>, kept out of its own addresses, and makes its readiness
    /// probe the resource's health check, which the dashboard shows and <c>WaitFor</c> waits on.
    /// </summary>
    public static IResourceBuilder<DotnetProjectResource> WithHealthProbes(this IResourceBuilder<DotnetProjectResource> project)
    {
#pragma warning disable ASPIREPROBES001 // Aspire marks its probes experimental, and they are its only way to probe a port of its own.
        return project
            .WithHttpEndpoint(name: EndpointName, env: "Health__Port")
            .WithEndpointsInEnvironment(endpoint => endpoint.Name != EndpointName)
            .WithHttpProbe(ProbeType.Liveness, "/health/live", endpointName: EndpointName)
            .WithHttpProbe(ProbeType.Readiness, "/health/ready", timeoutSeconds: 5, endpointName: EndpointName);
#pragma warning restore ASPIREPROBES001
    }
}
