using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

public sealed class CustomDomainTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string ApiBicep = $"{Api}/{Api}.bicep";

    [Fact]
    public async Task WithoutACertificateTheNameIsBoundWithHttpsOff()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithExternalHttpEndpoints().WithCustomDomain(SiteHost(builder));
        });

        var api = Squeezed(files[ApiBicep]);
        Assert.Contains("paramsite_hoststring", api, StringComparison.Ordinal);
        Assert.Contains("customDomains:[{name:site_hostbindingType:'Disabled'}]", api, StringComparison.Ordinal);
    }

    // The site once refused every request, because its name had to be given to WithAzureAllowedHosts too.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task TheServiceAnswersForTheNameOnceWhicheverIsCalledFirst(bool domainFirst, bool repeated)
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var api = builder.AddDotnetProject(Api, Model.ApiProject).WithExternalHttpEndpoints();
            var host = SiteHost(builder);
            ReferenceExpression[] others = repeated ? [ReferenceExpression.Create($"{host}")] : [];
            _ = domainFirst
                ? api.WithCustomDomain(host).WithAzureAllowedHosts(others)
                : api.WithAzureAllowedHosts(others).WithCustomDomain(host);
        });

        Assert.Contains("_default_domain}'};${site_host}'", Squeezed(files[ApiBicep]).Replace("site_host_value", "site_host", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithACertificateTheNameIsServedWithIt()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            var certificate = builder.AddParameter("site-certificate-name", "orders-example-com-cert");
            builder.AddDotnetProject(Api, Model.ApiProject).WithExternalHttpEndpoints().WithCustomDomain(SiteHost(builder), certificate);
        });

        var api = Squeezed(files[ApiBicep]);
        Assert.Contains("paramsite_certificate_namestring", api, StringComparison.Ordinal);
        Assert.Contains("bindingType:(site_certificate_name!='')?'SniEnabled':'Disabled'", api, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheNameIsBoundBesideTheAppsOwnCustomization()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject)
                .WithExternalHttpEndpoints()
                .PublishAsOneContainerAppReplica()
                .WithCustomDomain(SiteHost(builder));
        });

        var api = Squeezed(files[ApiBicep]);
        Assert.Contains("maxReplicas:1", api, StringComparison.Ordinal);
        Assert.Contains("customDomains:", api, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToComposeTheNameIsNotBound()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithCustomDomain(SiteHost(builder));
        });

        Assert.DoesNotContain(files.Values, text => text.Contains("customDomains", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunHereItChangesNothing()
    {
        var builder = Model.CreateBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        var api = builder.AddDotnetProject(Api, Model.ApiProject).WithCustomDomain(SiteHost(builder));

        await Model.StartingAsync(builder);

        Assert.Empty(api.Resource.Annotations.OfType<AzureContainerAppCustomizationAnnotation>());
    }

    private static IResourceBuilder<ParameterResource> SiteHost(IDistributedApplicationBuilder builder) =>
        builder.AddParameter("site-host", "orders.example.com");
}
