using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Meadowlark.Foundation.ServiceDefaults.Health;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class HealthProbeTests
{
    private const string Api = "orders-api";

    [Fact]
    public void TheHealthEndpointIsAnHttpEndpointOfItsOwn()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();

        var endpoint = Assert.Single(api.Resource.Annotations.OfType<EndpointAnnotation>(), endpoint => endpoint.Name == HealthProbeBuilderExtensions.EndpointName);
        Assert.Equal("http", endpoint.UriScheme);
    }

    [Fact]
    public async Task TheServiceIsToldTheHealthPortInTheSettingTheServiceDefaultsRead()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal("{orders-api.bindings.health.targetPort}", environment["Health__Port"]);
    }

    [Fact]
    public async Task TheServicesOtherEndpointsDoNotIncludeTheHealthEndpoint()
    {
        // The template's API has an http endpoint from its launch profile.
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();

        var environment = await Model.EnvironmentAsync(api.Resource);

        var others = environment.Where(variable => variable.Key != "Health__Port").ToList();
        Assert.Contains(others, variable => variable.Value.Contains("bindings.http.", StringComparison.Ordinal));
        Assert.DoesNotContain(others, variable => variable.Value.Contains("bindings.health.", StringComparison.Ordinal));
    }

    [Fact]
    public void LivenessAndReadinessProbeThePathsTheServiceDefaultsAnswer()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();

        var probes = api.Resource.Annotations.OfType<EndpointProbeAnnotation>().ToDictionary(probe => probe.Type);
        Assert.Equal(2, probes.Count);
        Assert.Equal(HealthEndpoints.LivePath, probes[ProbeType.Liveness].Path);
        Assert.Equal(HealthEndpoints.ReadyPath, probes[ProbeType.Readiness].Path);
        Assert.Equal(5, probes[ProbeType.Readiness].TimeoutSeconds);
        Assert.All(probes.Values, probe => Assert.Equal(HealthProbeBuilderExtensions.EndpointName, probe.EndpointReference.EndpointName));
    }
}
