using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;

namespace Meadowlark.Foundation.AppHost.Tests;

// What acts only on Docker Compose must leave a service alone that is bound to another compute environment: Aspire stops
// the publish at a Compose customization on such a service.
public sealed class PublishedElsewhereTests
{
    private const string Api = "orders-api";

    private static readonly Dictionary<string, Action<IResourceBuilder<DotnetProjectResource>>> Calls = new(StringComparer.Ordinal)
    {
        [nameof(CertificateDataProtectionBuilderExtensions.WithCertificateDataProtection)] = api => api.WithCertificateDataProtection(),
        [nameof(ComposeJobBuilderExtensions.PublishAsComposeJob)] = api => api.PublishAsComposeJob(ComposeJobStart.OnRequest),
        [nameof(ComposeMemoryBuilderExtensions.WithComposeMemoryLimit)] = api => api.WithComposeMemoryLimit(512),
        [nameof(ComposeProxyBuilderExtensions.PublishBehindComposeProxy)] = api => api.PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks),
        [nameof(ComposeSettingBuilderExtensions.WithComposeSetting)] = api => api.WithComposeSetting("Flags__Export", "FLAGS_EXPORT"),
    };

    public static TheoryData<string> CallNames => [.. Calls.Keys];

    [Theory]
    [MemberData(nameof(CallNames))]
    public async Task TheServiceIsAsItWouldBeWithoutTheCall(string call)
    {
        var without = await StartedAsync(_ => { });
        var with = await StartedAsync(Calls[call]);

        Assert.DoesNotContain(with.Resource.Annotations, annotation => annotation is DockerComposeServiceCustomizationAnnotation);
        Assert.Equal(await Model.EnvironmentAsync(without.Resource), await Model.EnvironmentAsync(with.Resource));
    }

    [Fact]
    public async Task TheDeployIsNotAskedForTheCertificate()
    {
        // A deployment asks for every parameter in the model.
        var api = await StartedAsync(api => api.WithCertificateDataProtection());

        Assert.DoesNotContain(api.ApplicationBuilder.Resources, resource => resource is ParameterResource);
    }

    [Fact]
    public async Task HealthProbesAddNoComposeHealthcheck()
    {
        var api = await StartedAsync(api => api.WithHealthProbes());

        Assert.DoesNotContain(api.Resource.Annotations, annotation => annotation is DockerComposeServiceCustomizationAnnotation);
    }

    private static async Task<IResourceBuilder<DotnetProjectResource>> StartedAsync(Action<IResourceBuilder<DotnetProjectResource>> configure)
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddDockerComposeEnvironment("orders-env").WithDashboard(false);
        var elsewhere = builder.AddResource(new OtherEnvironment("orders-other"));
        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithComputeEnvironment(elsewhere);
        configure(api);
        await Model.StartingAsync(builder);
        return api;
    }

    private sealed class OtherEnvironment : Resource, IComputeEnvironmentResource
    {
        public OtherEnvironment(string name)
            : base(name)
        {
        }
    }
}
