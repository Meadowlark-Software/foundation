using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
using Aspire.Hosting.Dotnet;

namespace Meadowlark.Foundation.AppHost;

// Static because extension methods must be.

/// <summary>Provides extension methods that add health probes to a service that uses <c>Meadowlark.Foundation.ServiceDefaults</c>.</summary>
public static class HealthProbeBuilderExtensions
{
    /// <summary>The name of the health endpoint that the probes call.</summary>
    public const string EndpointName = "health";

    internal const string PortVariable = "Health__Port";
    internal const string LivePath = "/health/live";
    internal const string ReadyPath = "/health/ready";
    internal const int ReadyTimeoutSeconds = 5;

    private const int MaxPort = 65535;

    /// <summary>
    /// Adds the internal HTTP endpoint <see cref="EndpointName"/>, on the port named by <c>Health__Port</c>, and probes
    /// liveness at <c>/health/live</c> and readiness at <c>/health/ready</c>, the latter with a five-second timeout.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddServiceDefaults</c>.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <remarks>
    /// When the app host publishes, the endpoint listens on port 8081. See
    /// <see cref="WithHealthProbes(IResourceBuilder{DotnetProjectResource}, HealthProbeOptions)"/>.
    /// </remarks>
    public static IResourceBuilder<DotnetProjectResource> WithHealthProbes(this IResourceBuilder<DotnetProjectResource> service) =>
        service.WithHealthProbes(new HealthProbeOptions());

    /// <summary>
    /// Adds the internal HTTP endpoint <see cref="EndpointName"/>, on the port named by <c>Health__Port</c>, and probes
    /// liveness at <c>/health/live</c> and readiness at <c>/health/ready</c>, the latter with a five-second timeout.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddServiceDefaults</c>.</param>
    /// <param name="options">The options that override the defaults.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="HealthProbeOptions.PublishedPort"/> is not from 1 to 65535.</exception>
    /// <remarks>
    /// <para>
    /// The service's other endpoints are not told of the health endpoint, so it never serves the API. The endpoint is never
    /// external, even when <c>WithExternalHttpEndpoints</c> is called after this method. When the app host publishes, the
    /// endpoint listens on <see cref="HealthProbeOptions.PublishedPort"/> in the container; when it runs, Aspire picks a
    /// free port.
    /// </para>
    /// <para>
    /// When the service is published to Docker Compose, it gets a healthcheck that calls <c>/health/live</c> every 30
    /// seconds with bash's <c>/dev/tcp</c>, because the .NET images have no curl. Another service can wait for it with
    /// <c>service_healthy</c>. A healthcheck the app host sets with <c>PublishAsDockerComposeService</c> is kept
    /// instead.
    /// </para>
    /// <para>
    /// The check fails in an image without bash, such as the chiseled image the .NET SDK picks for a project with
    /// <c>PublishAot</c> or a chiseled <c>ContainerFamily</c>, so the service never becomes healthy. For such a
    /// service, set a base image with bash in <c>ContainerBaseImage</c>, set a healthcheck its image can run with
    /// <c>PublishAsDockerComposeService</c>, or, when nothing waits on the service, set one whose <c>Test</c> is
    /// <c>["NONE"]</c>.
    /// </para>
    /// <para>
    /// The port is read when the app starts, so a port the app host changes with <c>WithEndpoint</c> is the one every probe
    /// uses. The app throws <see cref="InvalidOperationException"/> as it starts when that port is also another endpoint's.
    /// The endpoint is marked internal only when the app starts, so a model read before then shows it as external when
    /// <c>WithExternalHttpEndpoints</c> was called after this method.
    /// </para>
    /// </remarks>
    public static IResourceBuilder<DotnetProjectResource> WithHealthProbes(
        this IResourceBuilder<DotnetProjectResource> service, HealthProbeOptions options)
    {
        var port = options.PublishedPort;
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, MaxPort, nameof(options));

        var publishing = service.ApplicationBuilder.ExecutionContext.IsPublishMode;
#pragma warning disable ASPIREPROBES001 // Aspire marks its probes experimental, and they are its only way to probe a port of its own.
        service
            .WithHttpEndpoint(targetPort: publishing ? port : null, name: EndpointName, env: PortVariable)
            .WithEndpointsInEnvironment(endpoint => endpoint.Name != EndpointName)
            .WithHttpProbe(ProbeType.Liveness, LivePath, endpointName: EndpointName)
            .WithHttpProbe(ProbeType.Readiness, ReadyPath, timeoutSeconds: ReadyTimeoutSeconds, endpointName: EndpointName);
#pragma warning restore ASPIREPROBES001

        // Decided as the app starts, run or published, once every resource, binding and endpoint is in the model, and before
        // the orchestrator or any publisher reads them. WithExternalHttpEndpoints marks every endpoint there is when it is
        // called, so one called after this marks the health endpoint too, and Aspire gives no earlier moment to undo it.
        // A Compose customization added for a service that is not published to Compose stops the publish, so the
        // healthcheck is added only for one that is.
        var endpoint = service.Resource.Annotations.OfType<EndpointAnnotation>().Single(endpoint => endpoint.Name == EndpointName);
        service.ApplicationBuilder.Eventing.Subscribe<BeforeStartEvent>((started, _) =>
        {
            endpoint.IsExternal = false;
            if (!publishing)
            {
                return Task.CompletedTask;
            }

            // The app host may have moved the port since, as Health__Port and the platform's probes follow it.
            var healthPort = endpoint.TargetPort ?? port;
            RefuseSharedPort(service.Resource, healthPort);
            if (PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is DockerComposeEnvironmentResource)
            {
                // Added after the app host's own customizations, so it leaves a healthcheck they set.
                service.WithAnnotation(new DockerComposeServiceCustomizationAnnotation(
                    (_, composeService) => composeService.Healthcheck ??= LivenessCheck(healthPort)));
            }

            return Task.CompletedTask;
        });

        return service;
    }

    // Only ports the model fixes are compared: one left to the deployment, such as the API's HTTP_PORTS, is not known here.
    private static void RefuseSharedPort(DotnetProjectResource service, int healthPort)
    {
        var other = service.Annotations.OfType<EndpointAnnotation>()
            .FirstOrDefault(endpoint => endpoint.Name != EndpointName && endpoint.TargetPort == healthPort);
        if (other is not null)
        {
            throw new InvalidOperationException(
                $"The {EndpointName} endpoint of '{service.Name}' listens on port {healthPort} in the container, as does its '{other.Name}' "
                + $"endpoint; expected a port of its own. Give HealthProbeOptions.PublishedPort, or the '{other.Name}' endpoint's target port, "
                + "another port.");
        }
    }

    // HTTP/1.0 needs no Host header, and the first line of the answer carries the status.
    internal static Healthcheck LivenessCheck(int port) => new()
    {
        Test = ["CMD", "bash", "-c", $"exec 3<>/dev/tcp/127.0.0.1/{port} && printf 'GET {LivePath} HTTP/1.0\\r\\n\\r\\n' >&3 && head -n 1 <&3 | grep -q ' 200 '"],
        Interval = "30s",
        Timeout = "5s",
        Retries = 3,
        StartPeriod = "30s",
    };
}
