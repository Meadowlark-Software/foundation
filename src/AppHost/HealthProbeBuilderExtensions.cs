using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

/// <summary>Health probes of a service that answers them as <c>Meadowlark.Foundation.ServiceDefaults</c> does.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class HealthProbeBuilderExtensions
{
    /// <summary>The name of the endpoint the probes ask.</summary>
    public const string EndpointName = "health";

    internal const string PortVariable = "Health__Port";
    internal const string LivePath = "/health/live";
    internal const string ReadyPath = "/health/ready";
    internal const int ReadyTimeoutSeconds = 5;

    /// <summary>
    /// Gives a service an HTTP endpoint, <see cref="EndpointName"/>, on the port <c>Health__Port</c> names, where the
    /// service defaults' health server listens, and probes it: liveness at <c>/health/live</c> and readiness at
    /// <c>/health/ready</c>, with five seconds to answer. The service's other endpoints are not told of it, so it never
    /// serves the API.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddServiceDefaults</c>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<DotnetProjectResource> WithHealthProbes(this IResourceBuilder<DotnetProjectResource> service)
    {
#pragma warning disable ASPIREPROBES001 // Aspire marks its probes experimental, and they are its only way to probe a port of its own.
        return service
            .WithHttpEndpoint(name: EndpointName, env: PortVariable)
            .WithEndpointsInEnvironment(endpoint => endpoint.Name != EndpointName)
            .WithHttpProbe(ProbeType.Liveness, LivePath, endpointName: EndpointName)
            .WithHttpProbe(ProbeType.Readiness, ReadyPath, timeoutSeconds: ReadyTimeoutSeconds, endpointName: EndpointName);
#pragma warning restore ASPIREPROBES001
    }
}
