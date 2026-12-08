using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Meadowlark.Foundation.Tests.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ProjectHostTests
{
    private const string Api = "orders-api";
    private const string LimitVariable = "Orders__Limit";
    private const string Limit = "5";
    private const string OtherLimit = "7";
    private const string UnreadVariable = "Orders__Unread";

    [Fact]
    public async Task AHostGivenOnlyKeysItReadsBuildsWithTheirValues()
    {
        var api = PublishedApi().WithEnvironment(LimitVariable, Limit);

        using var host = await BuildAsync(api.Resource, TestHosts.OrdersApiAsync);

        Assert.Equal(5, host.Services.GetRequiredService<TestHosts.OrdersSettings>().Limit);
    }

    [Fact]
    public async Task AKeyTheAppHostGivesAndTheHostDoesNotReadStopsTheBuild()
    {
        var api = PublishedApi().WithEnvironment(UnreadVariable, Limit);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildAsync(api.Resource, TestHosts.OrdersApiAsync));

        Assert.Contains("Orders:Unread is not a setting", refusal.Message, StringComparison.Ordinal);
        Assert.Contains($"the app host gives {Api}", refusal.Message, StringComparison.Ordinal);
        Assert.NotNull(refusal.InnerException);
    }

    [Fact]
    public async Task APublishedWebHostNotToldOfTheIngressStopsTheBuild()
    {
        // Aspire has every published project read the forwarded headers itself.
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildAsync(api.Resource, TestHosts.OrdersApiAsync));

        Assert.Contains("TrustAnyProxy", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheIngressNetworkSatisfiesTheWebDefaults()
    {
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress("100.100.0.0/16");

        using var host = await BuildAsync(api.Resource, TestHosts.OrdersApiAsync);

        Assert.NotNull(host);
    }

    [Fact]
    public async Task TheHostIsBuiltButNotRun()
    {
        var api = PublishedApi();
        var startedBefore = Volatile.Read(ref TestHosts.RecordingService.Started);

        using var host = await BuildAsync(api.Resource, TestHosts.OrdersApiAsync);

        Assert.Equal(startedBefore, Volatile.Read(ref TestHosts.RecordingService.Started));
    }

    [Fact]
    public async Task TheHostRunsInProductionFromItsProjectsDirectory()
    {
        var api = PublishedApi();

        using var host = await BuildAsync(api.Resource, TestHosts.OrdersApiAsync);

        var environment = host.Services.GetRequiredService<IHostEnvironment>();
        Assert.Equal(Environments.Production, environment.EnvironmentName);
        Assert.Equal(
            Path.Combine(RepositoryRoot, "src", "Templates", "content", "Repository", "src", "Web.Api.Host"),
            environment.ContentRootPath.TrimEnd(Path.DirectorySeparatorChar));
    }

    [Fact]
    public async Task AValueGivenInPlaceOfTheAppHostsIsWhatTheHostReads()
    {
        var api = PublishedApi().WithEnvironment(LimitVariable, Limit);

        using var host = await BuildAsync(
            api.Resource, TestHosts.OrdersApiAsync, new ProjectHostOptions { Values = new Dictionary<string, string> { [LimitVariable] = OtherLimit } });

        Assert.Equal(7, host.Services.GetRequiredService<TestHosts.OrdersSettings>().Limit);
    }

    [Fact]
    public async Task AValueForAVariableTheAppHostDoesNotGiveIsRefused()
    {
        var api = PublishedApi();

        var refusal = await Assert.ThrowsAsync<ArgumentException>(() => BuildAsync(
            api.Resource, TestHosts.OrdersApiAsync, new ProjectHostOptions { Values = new Dictionary<string, string> { [LimitVariable] = Limit } }));

        Assert.Contains($"gives {Api} no {LimitVariable}", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOptionCheckedAsTheHostStartsIsChecked()
    {
        var job = Model.CreatePublishBuilder().AddExecutable("orders-job", "dotnet", ".").WithEnvironment(LimitVariable, "0");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildAsync(job.Resource, TestHosts.OrdersJob));

        Assert.Contains("Limit", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AGenericHostGivenValidSettingsBuilds()
    {
        var job = Model.CreatePublishBuilder().AddExecutable("orders-job", "dotnet", ".").WithEnvironment(LimitVariable, Limit);

        using var host = await BuildAsync(job.Resource, TestHosts.OrdersJob);

        Assert.NotNull(host);
    }

    [Fact]
    public async Task RunTheEnvironmentIsTheOneARunningAppHostGives()
    {
        var job = Model.CreateBuilder().AddExecutable("orders-job", "dotnet", ".").WithEnvironment(LimitVariable, "0");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BuildAsync(job.Resource, TestHosts.OrdersJob, new ProjectHostOptions { Operation = DistributedApplicationOperation.Run }));

        Assert.Contains("Limit", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEntryPointThatThrowsBeforeBuildingStopsTheBuildWithItsException()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildAsync(PublishedApi().Resource, TestHosts.Failing));

        Assert.Equal(TestHosts.FailureMessage, refusal.InnerException?.Message);
    }

    [Fact]
    public async Task AnEntryPointThatBuildsNoHostIsRefused()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildAsync(PublishedApi().Resource, TestHosts.Empty));

        Assert.Contains("without building a host", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAssemblyWithNoEntryPointIsRefused()
    {
        var refusal = await Assert.ThrowsAsync<ArgumentException>(
            () => ProjectHost.BuildAsync(PublishedApi().Resource, typeof(ProjectHost).Assembly, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("has no entry point", refusal.Message, StringComparison.Ordinal);
    }

    private static IResourceBuilder<DotnetProjectResource> PublishedApi() =>
        Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress();

    private static Task<IHost> BuildAsync(IResourceWithEnvironment resource, Func<string[], Task> entryPoint, ProjectHostOptions? options = null) =>
        ProjectHost.BuildAsync(resource, entryPoint, "orders", options ?? new ProjectHostOptions(), TimeProvider.System, TestContext.Current.CancellationToken);

    private static Task<IHost> BuildAsync(IResourceWithEnvironment resource, Action<string[]> entryPoint, ProjectHostOptions? options = null) =>
        BuildAsync(resource, args =>
        {
            entryPoint(args);
            return Task.CompletedTask;
        }, options);
}
