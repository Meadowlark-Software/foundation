using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Azure;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Meadowlark.Foundation.Tests.Shared.RepositoryFiles;

namespace Meadowlark.Foundation.AppHost.Testing.Tests;

public sealed class ProjectHostTests
{
    private const string Api = "orders-api";
    private const string Job = "orders-job";
    private const string LimitVariable = "Orders__Limit";
    private const string Limit = "5";
    private const string OtherLimit = "7";
    private const string UnreadVariable = "Orders__Unread";
    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(200);

    [Fact]
    public async Task AHostGivenOnlyKeysItReadsBuildsWithTheirValues()
    {
        var api = ContainerAppsApi().WithEnvironment(LimitVariable, Limit);

        using var host = await BuildWebAsync(api.Resource, TestHosts.OrdersApiAsync);

        Assert.Equal(5, host.Services.GetRequiredService<TestHosts.OrdersSettings>().Limit);
    }

    [Fact]
    public async Task AKeyTheAppHostGivesAndTheHostDoesNotReadStopsTheBuild()
    {
        var api = ContainerAppsApi().WithEnvironment(UnreadVariable, Limit);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildWebAsync(api.Resource, TestHosts.OrdersApiAsync));

        Assert.Contains("Orders:Unread is not a setting", refusal.Message, StringComparison.Ordinal);
        Assert.Contains($"the app host gives {Api}", refusal.Message, StringComparison.Ordinal);
        Assert.NotNull(refusal.InnerException);
    }

    [Fact]
    public async Task APublishedWebHostNotToldOfTheIngressStopsTheBuild()
    {
        // Aspire enables forwarded headers for every published project that has an endpoint.
        var api = Model.CreatePublishBuilder().AddDotnetProject(Api, Model.ApiProject);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildWebAsync(api.Resource, TestHosts.OrdersApiAsync));

        Assert.Contains("TrustAnyProxy", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheIngressNetworkSatisfiesTheWebDefaults()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment("orders-env");
        var api = builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngress("100.100.0.0/16");

        using var host = await BuildWebAsync(api.Resource, TestHosts.OrdersApiAsync);

        Assert.NotNull(host);
    }

    [Fact]
    public async Task AnApiShapedAsTheTemplatesWithHealthProbesBuilds()
    {
        var api = ContainerAppsApi().WithHealthProbes();

        using var host = await BuildWebAsync(api.Resource, TestHosts.TemplateApiAsync);

        Assert.NotNull(host);
    }

    [Fact]
    public async Task TheHostIsBuiltButNotRun()
    {
        var startedBefore = Volatile.Read(ref TestHosts.RecordingService.Started);

        using var host = await BuildWebAsync(ContainerAppsApi().Resource, TestHosts.OrdersApiAsync);

        Assert.Equal(startedBefore, Volatile.Read(ref TestHosts.RecordingService.Started));
    }

    [Fact]
    public async Task AHostBuiltAfterTheTimeoutIsStoppedBeforeItRuns()
    {
        var release = new TaskCompletionSource();
        var aborted = new TaskCompletionSource();
        var startedBefore = Volatile.Read(ref TestHosts.RecordingService.Started);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildWebAsync(
            ContainerAppsApi().Resource, args => TestHosts.LateApiAsync(args, release.Task, aborted), new ProjectHostOptions { Timeout = ShortTimeout }));
        release.SetResult();
        await aborted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Contains("built no host within", refusal.Message, StringComparison.Ordinal);
        Assert.Equal(startedBefore, Volatile.Read(ref TestHosts.RecordingService.Started));
    }

    [Fact]
    public async Task TheHostRunsInProductionFromItsProjectsDirectory()
    {
        using var host = await BuildWebAsync(ContainerAppsApi().Resource, TestHosts.OrdersApiAsync);

        var environment = host.Services.GetRequiredService<IHostEnvironment>();
        Assert.Equal(Environments.Production, environment.EnvironmentName);
        Assert.Equal(
            Path.Combine(RepositoryRoot, "src", "Templates", "content", "Repository", "src", "Web.Api.Host"),
            environment.ContentRootPath.TrimEnd(Path.DirectorySeparatorChar));
    }

    [Fact]
    public async Task AGenericHostIsNotGivenAspNetsVariablesWithoutTheirPrefix()
    {
        var job = Model.CreatePublishBuilder().AddExecutable(Job, "dotnet", ".").WithEnvironment("ASPNETCORE_ENVIRONMENT", "Staging");

        using var host = await BuildGenericAsync(job.Resource, TestHosts.ConfigurationJob);

        var given = host.Services.GetRequiredService<TestHosts.GivenConfiguration>().Values;
        Assert.Equal("Staging", given["ASPNETCORE_ENVIRONMENT"]);
        Assert.Equal(Environments.Production, host.Services.GetRequiredService<IHostEnvironment>().EnvironmentName);
    }

    [Fact]
    public async Task AValueGivenInPlaceOfTheAppHostsIsWhatTheHostReads()
    {
        var api = ContainerAppsApi().WithEnvironment(LimitVariable, Limit);

        using var host = await BuildWebAsync(
            api.Resource, TestHosts.OrdersApiAsync, new ProjectHostOptions { Values = new Dictionary<string, string> { [LimitVariable] = OtherLimit } });

        Assert.Equal(7, host.Services.GetRequiredService<TestHosts.OrdersSettings>().Limit);
    }

    [Fact]
    public async Task AValueIsMatchedToItsVariableWhateverItsCase()
    {
        var api = ContainerAppsApi().WithEnvironment(LimitVariable, Limit);

        using var host = await BuildWebAsync(
            api.Resource, TestHosts.OrdersApiAsync, new ProjectHostOptions { Values = new Dictionary<string, string> { ["ORDERS__LIMIT"] = OtherLimit } });

        Assert.Equal(7, host.Services.GetRequiredService<TestHosts.OrdersSettings>().Limit);
    }

    [Fact]
    public async Task AValueForAVariableTheAppHostDoesNotGiveIsRefused()
    {
        var refusal = await Assert.ThrowsAsync<ArgumentException>(() => BuildWebAsync(
            ContainerAppsApi().Resource,
            TestHosts.OrdersApiAsync,
            new ProjectHostOptions { Values = new Dictionary<string, string> { [LimitVariable] = Limit } }));

        Assert.Contains($"gives {Api} no {LimitVariable}", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AValueOnlyTheDeploymentSetsIsWhatTheHostReads()
    {
        using var host = await BuildWebAsync(
            ContainerAppsApi().Resource,
            TestHosts.OrdersApiAsync,
            new ProjectHostOptions { DeploymentValues = new Dictionary<string, string> { [LimitVariable] = OtherLimit } });

        Assert.Equal(7, host.Services.GetRequiredService<TestHosts.OrdersSettings>().Limit);
    }

    [Fact]
    public async Task ADeploymentValueTheAppHostNowGivesIsRefused()
    {
        var api = ContainerAppsApi().WithEnvironment(LimitVariable, Limit);

        var refusal = await Assert.ThrowsAsync<ArgumentException>(() => BuildWebAsync(
            api.Resource,
            TestHosts.OrdersApiAsync,
            new ProjectHostOptions { DeploymentValues = new Dictionary<string, string> { ["ORDERS__LIMIT"] = OtherLimit } }));

        Assert.Contains("Remove it from ProjectHostOptions.DeploymentValues", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AResourceTheAppHostDoesNotHaveIsRefusedWithTheOnesItHas()
    {
        var resources = new IResource[] { OrdersJob().Resource, ContainerAppsApi().Resource };

        var refusal = Assert.Throws<ArgumentException>(() => ProjectHost.ResourceNamed(resources, "orders"));

        Assert.Contains($"{Api}, {Job}", refusal.Message, StringComparison.Ordinal);
        Assert.Same(resources[0], ProjectHost.ResourceNamed(resources, Job));
    }

    [Fact]
    public async Task ALibraryGivenAsTheAppHostIsRefused()
    {
        var library = typeof(ProjectHost).Assembly;

        var refusal = await Assert.ThrowsAsync<ArgumentException>(
            () => ProjectHost.BuildPublishedAsync(library, Api, library, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("Pass the app host's assembly", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APublishedAppHostIsNotReadAsARunningOne()
    {
        var library = typeof(ProjectHost).Assembly;

        await Assert.ThrowsAsync<ArgumentException>(() => ProjectHost.BuildPublishedAsync(
            library, Api, library, new ProjectHostOptions { Operation = DistributedApplicationOperation.Run }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AnOptionCheckedAsTheHostStartsIsChecked()
    {
        var job = Model.CreatePublishBuilder().AddExecutable(Job, "dotnet", ".").WithEnvironment(LimitVariable, "0");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildGenericAsync(job.Resource, TestHosts.OrdersJob));

        Assert.Contains("Limit", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOptionThatCannotBeBoundNamesTheHostAndTheExpressionsLeft()
    {
        var job = Model.CreatePublishBuilder().AddExecutable(Job, "dotnet", ".").WithEnvironment(LimitVariable, "{orders-db.port}");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildGenericAsync(job.Resource, TestHosts.OrdersJob));

        Assert.Contains($"the app host gives {Job}", refusal.Message, StringComparison.Ordinal);
        Assert.Contains($"{LimitVariable} are expressions that a deployment resolves", refusal.Message, StringComparison.Ordinal);
    }

    // The host runs in Production, where .NET does not check services, so a missing one fails only when it is first needed.
    [Fact]
    public async Task EachServiceTheHostCannotMakeIsNamed()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildGenericAsync(OrdersJob().Resource, TestHosts.IncompleteJob));

        Assert.Contains($"the app host gives {Job}", refusal.Message, StringComparison.Ordinal);
        Assert.Contains($"{nameof(TestHosts.IPrices)}' while attempting to activate '{typeof(TestHosts.Quotes)}'", refusal.Message, StringComparison.Ordinal);
        Assert.Contains(
            $"Cannot consume scoped service '{typeof(TestHosts.Basket)}' from singleton '{typeof(TestHosts.BasketCount)}'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWebHostsServicesAreCheckedToo()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildWebAsync(ContainerAppsApi().Resource, TestHosts.IncompleteApiAsync));

        Assert.Contains($"{nameof(TestHosts.IPrices)}' while attempting to activate '{typeof(TestHosts.Quotes)}'", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMissingServiceIsNotPutDownToAnExpressionADeploymentResolves()
    {
        var job = OrdersJob().WithEnvironment(UnreadVariable, "{orders-db.port}");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildGenericAsync(job.Resource, TestHosts.IncompleteJob));

        Assert.DoesNotContain(UnreadVariable, refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckingTheServicesMakesNoneAndLeavesTheHostsOwnContainerAsItWas()
    {
        using var host = await BuildGenericAsync(OrdersJob().Resource, TestHosts.UnmadeJob);

        Assert.Equal(0, host.Services.GetRequiredService<TestHosts.Makings>().Count);
        // Resolves a scoped service from the root, which a container that validates scopes refuses.
        Assert.NotNull(host.Services.GetRequiredService<TestHosts.CountedBasket>());
        Assert.Equal(1, host.Services.GetRequiredService<TestHosts.Makings>().Count);
    }

    [Fact]
    public async Task AGenericHostGivenValidSettingsBuilds()
    {
        var job = Model.CreatePublishBuilder().AddExecutable(Job, "dotnet", ".").WithEnvironment(LimitVariable, Limit);

        using var host = await BuildGenericAsync(job.Resource, TestHosts.OrdersJob);

        Assert.NotNull(host);
    }

    [Fact]
    public async Task RunTheEnvironmentIsTheOneARunningAppHostGives()
    {
        var job = Model.CreateBuilder().AddExecutable(Job, "dotnet", ".").WithEnvironment(LimitVariable, "0");

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => BuildGenericAsync(job.Resource, TestHosts.OrdersJob, new ProjectHostOptions { Operation = DistributedApplicationOperation.Run }));

        Assert.Contains("Limit", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAnEndpointNeverAllocatedStopsTheReadAtTheTimeout()
    {
        var api = Model.CreateBuilder().AddDotnetProject(Api, Model.ApiProject);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildWebAsync(
            api.Resource, TestHosts.OrdersApiAsync, new ProjectHostOptions { Operation = DistributedApplicationOperation.Run, Timeout = ShortTimeout }));

        Assert.Contains("start the app host first", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnEntryPointThatThrowsBeforeBuildingStopsTheBuildWithItsException()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildGenericAsync(ContainerAppsApi().Resource, TestHosts.Failing));

        Assert.Equal(TestHosts.FailureMessage, refusal.InnerException?.Message);
    }

    [Fact]
    public async Task AnEntryPointThatBuildsNoHostIsRefused()
    {
        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => BuildGenericAsync(ContainerAppsApi().Resource, TestHosts.Empty));

        Assert.Contains("without building a host", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAssemblyWithNoEntryPointIsRefused()
    {
        var refusal = await Assert.ThrowsAsync<ArgumentException>(
            () => ProjectHost.BuildAsync(ContainerAppsApi().Resource, typeof(ProjectHost).Assembly, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Contains("has no entry point", refusal.Message, StringComparison.Ordinal);
    }

    private static IResourceBuilder<ExecutableResource> OrdersJob() => Model.CreatePublishBuilder().AddExecutable(Job, "dotnet", ".");

    private static IResourceBuilder<DotnetProjectResource> ContainerAppsApi()
    {
        var builder = Model.CreatePublishBuilder();
        builder.AddAzureContainerAppEnvironment("orders-env");
        return builder.AddDotnetProject(Api, Model.ApiProject).PublishBehindContainerAppsIngressTrustingAnyProxy();
    }

    private static Task<IHost> BuildWebAsync(IResourceWithEnvironment resource, Func<string[], Task> entryPoint, ProjectHostOptions? options = null) =>
        BuildAsync(resource, entryPoint, webHost: true, options);

    private static Task<IHost> BuildGenericAsync(IResourceWithEnvironment resource, Action<string[]> entryPoint, ProjectHostOptions? options = null) =>
        BuildAsync(
            resource,
            args =>
            {
                entryPoint(args);
                return Task.CompletedTask;
            },
            webHost: false,
            options);

    private static Task<IHost> BuildAsync(IResourceWithEnvironment resource, Func<string[], Task> entryPoint, bool webHost, ProjectHostOptions? options) =>
        ProjectHost.BuildAsync(
            resource, entryPoint, new HostShape("orders", webHost), options ?? new ProjectHostOptions(), TimeProvider.System, TestContext.Current.CancellationToken);
}
