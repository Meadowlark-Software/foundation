using Aspire.Hosting.Dotnet;

namespace Meadowlark.Starling.AppHost;

// Static because extension methods must be.
internal static class HealthProbeExtensions
{
    private const string EndpointName = "health";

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
