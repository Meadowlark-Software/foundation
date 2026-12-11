using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ContainerAppsTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string IngressNetwork = "100.100.0.0/16";

    [Fact]
    public void ThePublishBuilderIsInPublishMode()
    {
        Assert.True(Model.CreatePublishBuilder().ExecutionContext.IsPublishMode);
        Assert.False(Model.CreateBuilder().ExecutionContext.IsPublishMode);
    }

    [Fact]
    public async Task PublishedToContainerAppsTheServiceReadsTheForwardedHeadersFromAnySender()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal("true", environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"]);
        Assert.Equal("true", environment["ForwardedHeaders__TrustAnyProxy"]);
        Assert.DoesNotContain("ForwardedHeaders__KnownNetworks__0", environment.Keys);
    }

    [Fact]
    public async Task PublishedToContainerAppsWithTheIngressNetworkTheServiceReadsTheHeadersOnlyFromIt()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress(IngressNetwork);

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal("true", environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"]);
        Assert.Equal(IngressNetwork, environment["ForwardedHeaders__KnownNetworks__0"]);
        Assert.DoesNotContain("ForwardedHeaders__TrustAnyProxy", environment.Keys);
    }

    [Fact]
    public async Task TheDocumentedIngressNetworkIsTheOneTheServiceIsToldToTrust()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress(ContainerAppsBuilderExtensions.IngressNetwork);

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal(IngressNetwork, environment["ForwardedHeaders__KnownNetworks__0"]);
    }

    [Fact]
    public async Task AServiceBoundToContainerAppsBesideAnotherEnvironmentTrustsTheIngress()
    {
        var builder = Model.CreatePublishBuilder();
        var containerApps = builder.AddAzureContainerAppEnvironment(Environment);
        builder.AddResource(new OtherEnvironment("orders-compose"));
        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithComputeEnvironment(containerApps).PublishBehindContainerAppsIngress();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal("true", environment["ForwardedHeaders__TrustAnyProxy"]);
    }

    [Fact]
    public async Task PublishedToAnotherEnvironmentNoSenderIsTrusted()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddResource(new OtherEnvironment("orders-compose"));
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.DoesNotContain(environment.Keys, key => key.StartsWith("ForwardedHeaders__", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishedWithNoComputeEnvironmentNoSenderIsTrusted()
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress(IngressNetwork);

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.DoesNotContain(environment.Keys, key => key.StartsWith("ForwardedHeaders__", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunHereNothingChanges()
    {
        var builder = Model.CreateBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.DoesNotContain(environment.Keys, key => key.StartsWith("ForwardedHeaders__", StringComparison.Ordinal));
        Assert.DoesNotContain("ASPNETCORE_FORWARDEDHEADERS_ENABLED", environment.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ingress")]
    [InlineData("100.100.0.0/33")]
    public void AnIngressNetworkThatIsNotANetworkIsRefusedEvenRunHere(string network)
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress(network));

        Assert.Contains($"'{network}'", refusal.Message, StringComparison.Ordinal);
    }

    /// <summary>A compute environment that is not Container Apps, as Docker Compose's or Kubernetes' is.</summary>
    private sealed class OtherEnvironment(string name) : Resource(name), IComputeEnvironmentResource;
}
