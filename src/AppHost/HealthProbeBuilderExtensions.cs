using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Docker.Resources.ServiceNodes;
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

    private const int MaxPort = 65535;

    /// <summary>
    /// Gives a service an HTTP endpoint, <see cref="EndpointName"/>, on the port <c>Health__Port</c> names, where the
    /// service defaults' health server listens, and probes it: liveness at <c>/health/live</c> and readiness at
    /// <c>/health/ready</c>, with five seconds to answer. The service's other endpoints are not told of it, so it never
    /// serves the API, and it is never external. Published, the endpoint listens on 8081; see
    /// <see cref="WithHealthProbes(IResourceBuilder{DotnetProjectResource}, HealthProbeOptions)"/>.
    /// </summary>
    /// <param name="service">The service, which calls <c>AddServiceDefaults</c>.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<DotnetProjectResource> WithHealthProbes(this IResourceBuilder<DotnetProjectResource> service) =>
        service.WithHealthProbes(new HealthProbeOptions());

    /// <summary>
    /// Gives a service an HTTP endpoint, <see cref="EndpointName"/>, on the port <c>Health__Port</c> names, where the
    /// service defaults' health server listens, and probes it: liveness at <c>/health/live</c> and readiness at
    /// <c>/health/ready</c>, with five seconds to answer. The service's other endpoints are not told of it, so it never
    /// serves the API.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The endpoint is never external, run or published, even when <c>WithExternalHttpEndpoints</c> is called after this:
    /// the ingress never offers it, and Container Apps, which takes one external endpoint, publishes the service.
    /// Published, the endpoint listens on <see cref="HealthProbeOptions.PublishedPort"/> in the container, so the
    /// platform's probes know where to ask. Run here, Aspire picks a free port.
    /// </para>
    /// <para>
    /// Published to Docker Compose, the service gets a healthcheck that asks <c>/health/live</c> every 30 seconds with
    /// bash's own <c>/dev/tcp</c>, as the .NET images have no curl, so Docker shows a service that stops answering as
    /// unhealthy and a service may wait for it with <c>service_healthy</c>. An image without bash, such as a chiseled one,
    /// fails the check; a healthcheck the app host sets with <c>PublishAsDockerComposeService</c> is kept instead.
    /// </para>
    /// <para>
    /// The port is read as the app starts, so one the app host moves with <c>WithEndpoint</c> is the one every probe asks,
    /// and the app stops as it starts, with an <see cref="InvalidOperationException"/>, when it is another endpoint's port
    /// too. The endpoint is marked internal only then, as Aspire gives no earlier moment, so a model read before the app
    /// starts shows it external when <c>WithExternalHttpEndpoints</c> was called after this.
    /// </para>
    /// </remarks>
    /// <param name="service">The service, which calls <c>AddServiceDefaults</c>.</param>
    /// <param name="options">Where the probes depart from the defaults.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="HealthProbeOptions.PublishedPort"/> is not from 1 to 65535.</exception>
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
