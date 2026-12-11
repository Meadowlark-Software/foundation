using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using Meadowlark.Foundation.ServiceDefaults.Health;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class HealthProbeTests
{
    private const string Api = "orders-api";
    private const int PublishedPort = 9091;

    public static TheoryData<bool> CallOrders => [true, false];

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

    [Fact]
    public void RunHereAspirePicksTheHealthPort()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes(new HealthProbeOptions { PublishedPort = PublishedPort });

        Assert.Null(HealthEndpoint(api.Resource).TargetPort);
    }

    [Fact]
    public void PublishedTheHealthEndpointListensOn8081()
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes();

        Assert.Equal(8081, HealthEndpoint(api.Resource).TargetPort);
    }

    [Fact]
    public void PublishedTheHealthEndpointListensOnTheGivenPort()
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes(new HealthProbeOptions { PublishedPort = PublishedPort });

        Assert.Equal(PublishedPort, HealthEndpoint(api.Resource).TargetPort);
    }

    [Theory]
    [MemberData(nameof(CallOrders))]
    public async Task RunTheHealthEndpointIsNeverExternalWhicheverIsCalledFirst(bool externalFirst)
    {
        var builder = Model.CreateBuilder();
        var api = ExternalApi(builder, externalFirst);

        await Model.StartingAsync(builder);

        Assert.False(HealthEndpoint(api.Resource).IsExternal);
        Assert.True(HttpEndpoint(api.Resource).IsExternal);
    }

    [Theory]
    [MemberData(nameof(CallOrders))]
    public async Task PublishedTheHealthEndpointIsNeverExternalWhicheverIsCalledFirst(bool externalFirst)
    {
        var builder = Model.CreatePublishBuilder();
        var api = ExternalApi(builder, externalFirst);

        await Model.StartingAsync(builder);

        Assert.False(HealthEndpoint(api.Resource).IsExternal);
        Assert.True(HttpEndpoint(api.Resource).IsExternal);
    }

    [Fact]
    public void AModelReadWithoutStartingShowsTheHealthEndpointInternalWhenTheOthersAreMadeExternalFirst()
    {
        // WithExternalHttpEndpoints marks only the endpoints there are; Aspire gives no moment before the app starts to
        // undo it for one added later, so a model read before then sees the health endpoint internal only in this order.
        var api = ExternalApi(Model.CreateBuilder(), externalFirst: true);

        Assert.False(HealthEndpoint(api.Resource).IsExternal);
        Assert.True(HttpEndpoint(api.Resource).IsExternal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void APublishedPortThatIsNotAPortIsRefusedEvenRunHere(int port)
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(
            () => Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).WithHealthProbes(new HealthProbeOptions { PublishedPort = port }));

        Assert.Equal(port, refusal.ActualValue);
    }

    private static IResourceBuilder<DotnetProjectResource> ExternalApi(IDistributedApplicationBuilder builder, bool externalFirst)
    {
        var api = builder.AddDotnetProject(Api, Model.ApiProject);
        return externalFirst ? api.WithExternalHttpEndpoints().WithHealthProbes() : api.WithHealthProbes().WithExternalHttpEndpoints();
    }

    // The template's API has an http endpoint from its launch profile.
    private static EndpointAnnotation HttpEndpoint(DotnetProjectResource resource) =>
        Assert.Single(resource.Annotations.OfType<EndpointAnnotation>(), endpoint => endpoint.Name == "http");

    private static EndpointAnnotation HealthEndpoint(DotnetProjectResource resource) =>
        Assert.Single(resource.Annotations.OfType<EndpointAnnotation>(), endpoint => endpoint.Name == HealthProbeBuilderExtensions.EndpointName);
}
