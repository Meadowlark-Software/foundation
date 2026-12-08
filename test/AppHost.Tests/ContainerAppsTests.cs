using Aspire.Hosting;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ContainerAppsTests
{
    private const string Api = "orders-api";
    private const string IngressNetwork = "100.100.0.0/16";

    [Fact]
    public void ThePublishBuilderIsInPublishMode()
    {
        Assert.True(Model.CreatePublishBuilder().ExecutionContext.IsPublishMode);
        Assert.False(Model.CreateBuilder().ExecutionContext.IsPublishMode);
    }

    [Fact]
    public async Task PublishedTheServiceReadsTheForwardedHeadersFromAnySender()
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal("true", environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"]);
        Assert.Equal("true", environment["ForwardedHeaders__TrustAnyProxy"]);
        Assert.DoesNotContain("ForwardedHeaders__KnownNetworks__0", environment.Keys);
    }

    [Fact]
    public async Task PublishedWithTheIngressNetworkTheServiceReadsTheHeadersOnlyFromIt()
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress(IngressNetwork);

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.Equal("true", environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"]);
        Assert.Equal(IngressNetwork, environment["ForwardedHeaders__KnownNetworks__0"]);
        Assert.DoesNotContain("ForwardedHeaders__TrustAnyProxy", environment.Keys);
    }

    [Fact]
    public async Task RunHereNothingChanges()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress();

        var environment = await Model.EnvironmentAsync(api.Resource);

        Assert.DoesNotContain(environment.Keys, key => key.StartsWith("ForwardedHeaders__", StringComparison.Ordinal));
        Assert.DoesNotContain("ASPNETCORE_FORWARDEDHEADERS_ENABLED", environment.Keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData("100.100.0.5")]
    [InlineData("ingress")]
    public void AnIngressNetworkThatIsNotANetworkIsRefusedEvenRunHere(string network)
    {
        var refusal = Assert.Throws<ArgumentException>(
            () => Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress(network));

        Assert.Contains($"'{network}'", refusal.Message, StringComparison.Ordinal);
    }
}
