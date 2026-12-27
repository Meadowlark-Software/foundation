using Aspire.Hosting;
using Aspire.Hosting.Pipelines;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Azure.Tests;

public sealed class FloodShutOffTests
{
    private const string Api = "orders-api";
    private const string Environment = "orders-env";
    private const string Maintainer = "orders-maintainer";
    private const string Template = $"{Api}-flood-shut-off.module.bicep";

    private static readonly FloodShutOffOptions Limits = new() { MaxSentInGb = 5, MaxRequests = 500_000 };

    [Fact]
    public async Task PublishedTheTemplateStopsTheAppAtTheLimitsGiven()
    {
        var template = await TemplateAsync(Limits);

        Assert.Contains($"param appName string = '{Api}'\n", template, StringComparison.Ordinal);
        Assert.Contains("param maxBytesSent int = 5000000000\n", template, StringComparison.Ordinal);
        Assert.Contains("param maxRequests int = 500000\n", template, StringComparison.Ordinal);
        Assert.Contains("'Microsoft.App/containerApps/stop/action'", template, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoActionGroupNoOneIsToldOrWarned()
    {
        var template = await TemplateAsync(Limits);

        Assert.Contains("param actionGroupName string = ''\n", template, StringComparison.Ordinal);
        Assert.Contains("param warnAtBytesSent int = 0\n", template, StringComparison.Ordinal);
        Assert.Contains("param warnAtRequests int = 0\n", template, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheActionGroupIsToldAndWarnedAtTheLowerLimits()
    {
        var template = await TemplateAsync(Limits with { ActionGroupName = Maintainer, WarnAtSentInGb = 0.5, WarnAtRequests = 50_000 });

        Assert.Contains($"param actionGroupName string = '{Maintainer}'\n", template, StringComparison.Ordinal);
        Assert.Contains("param warnAtBytesSent int = 500000000\n", template, StringComparison.Ordinal);
        Assert.Contains("param warnAtRequests int = 50000\n", template, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActionGroupsNameIsWrittenAsBicepText()
    {
        var template = await TemplateAsync(Limits with { ActionGroupName = "Dana's ${team}" });

        Assert.Contains(@"param actionGroupName string = 'Dana\'s \${team}'" + "\n", template, StringComparison.Ordinal);
    }

    // The identity that deploys usually may not create a role, so a deployment that included the template would fail.
    [Fact]
    public async Task TheDeploymentDoesNotApplyTheTemplate()
    {
        var files = await PublishedAsync(Limits);

        Assert.DoesNotContain("flood-shut-off", files["main.bicep"], StringComparison.Ordinal);
        Assert.DoesNotContain(files, file => file.Key != Template && file.Value.Contains("roleDefinitions@", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EachServiceGetsATemplateOfItsOwn()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            builder.AddDotnetProject(Api, Model.ApiProject).WithFloodShutOff(Limits);
            builder.AddDotnetProject("orders-site", Model.ApiProject).WithFloodShutOff(Limits with { MaxRequests = 1_000 });
        });

        Assert.Contains("param maxRequests int = 500000\n", files[Template], StringComparison.Ordinal);
        Assert.Contains("param appName string = 'orders-site'\n", files["orders-site-flood-shut-off.module.bicep"], StringComparison.Ordinal);
        Assert.Contains("param maxRequests int = 1000\n", files["orders-site-flood-shut-off.module.bicep"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedElsewhereNoTemplateIsWritten()
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment("compose");
            builder.AddDotnetProject(Api, Model.ApiProject).WithFloodShutOff(Limits);
        });

        Assert.NotEmpty(files);
        Assert.DoesNotContain(Template, files.Keys);
    }

    [Fact]
    public async Task PublishedAsAJobTheServiceIsRefused()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment(Environment);
        builder.AddDotnetProject(Api, Model.ApiProject).WithFloodShutOff(Limits).PublishAsAzureContainerAppJob();

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => Model.StartingAsync(builder));

        Assert.Contains($"'{Api}' is published as a job", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RunHereItAddsNoStep()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);
        var before = api.Resource.Annotations.OfType<PipelineStepAnnotation>().Count();

        api.WithFloodShutOff(Limits);

        Assert.Equal(before, api.Resource.Annotations.OfType<PipelineStepAnnotation>().Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    // A number of bytes given as GB, which would never stop the app.
    [InlineData(5_000_000_000)]
    public void ALimitOnGbSentThatMakesNoSenseIsRefusedOnTheFirstRun(double maxSentInGb) =>
        Assert.Contains("MaxSentInGb", Refused(Limits with { MaxSentInGb = maxSentInGb }).Message, StringComparison.Ordinal);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ALimitOnRequestsThatMakesNoSenseIsRefusedOnTheFirstRun(int maxRequests) =>
        Assert.Contains("MaxRequests", Refused(Limits with { MaxRequests = maxRequests }).Message, StringComparison.Ordinal);

    [Theory]
    [InlineData(0)]
    [InlineData(double.NaN)]
    [InlineData(5)]
    public void AWarningOnGbSentThatWouldNotComeFirstIsRefused(double warnAtSentInGb) =>
        Assert.Contains(
            "WarnAtSentInGb", Refused(Limits with { ActionGroupName = Maintainer, WarnAtSentInGb = warnAtSentInGb }).Message, StringComparison.Ordinal);

    [Theory]
    [InlineData(0)]
    [InlineData(500_000)]
    public void AWarningOnRequestsThatWouldNotComeFirstIsRefused(int warnAtRequests) =>
        Assert.Contains(
            "WarnAtRequests", Refused(Limits with { ActionGroupName = Maintainer, WarnAtRequests = warnAtRequests }).Message, StringComparison.Ordinal);

    [Fact]
    public void AWarningWithNoOneToWarnIsRefused()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);

        var refusal = Assert.Throws<ArgumentException>(() => api.WithFloodShutOff(Limits with { WarnAtRequests = 50_000 }));

        Assert.Contains("no ActionGroupName", refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/subscriptions/sub/resourceGroups/orders/providers/Microsoft.Insights/actionGroups/orders-maintainer")]
    public void WhatIsNotAnActionGroupsNameIsRefused(string actionGroupName)
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);

        var refusal = Assert.Throws<ArgumentException>(() => api.WithFloodShutOff(Limits with { ActionGroupName = actionGroupName }));

        Assert.Contains($"ActionGroupName is '{actionGroupName}'", refusal.Message, StringComparison.Ordinal);
    }

    private static ArgumentOutOfRangeException Refused(FloodShutOffOptions options)
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);
        return Assert.Throws<ArgumentOutOfRangeException>(() => api.WithFloodShutOff(options));
    }

    private static async Task<string> TemplateAsync(FloodShutOffOptions options) => (await PublishedAsync(options))[Template];

    private static Task<IReadOnlyDictionary<string, string>> PublishedAsync(FloodShutOffOptions options) => Model.PublishAsync(builder =>
    {
        builder.AddAzureContainerAppEnvironment(Environment);
        builder.AddDotnetProject(Api, Model.ApiProject).WithFloodShutOff(options);
    });
}
