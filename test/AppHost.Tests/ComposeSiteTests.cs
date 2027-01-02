using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposeSiteTests
{
    private const string Site = "orders";
    private const string Api = "orders-api";
    private const string Job = "orders-import";
    private const string ComposeFile = "docker-compose.yaml";

    [Fact]
    public async Task ASiteIsPublishedForAServerThatSeveralSitesShare()
    {
        var compose = (await Model.PublishAsync(builder => AddSite(builder)))[ComposeFile];

        var api = Squeezed(ComposeService(compose, Api));
        Assert.Contains("restart:\"unless-stopped\"", api, StringComparison.Ordinal);
        Assert.Contains("driver:\"journald\"", api, StringComparison.Ordinal);
        Assert.Contains("AllowedHosts:\"${SITE_HOST}\"", api, StringComparison.Ordinal);
        Assert.Contains("-\"caddy_sites\"", api, StringComparison.Ordinal);
        Assert.DoesNotContain("ports:", compose, StringComparison.Ordinal);
        Assert.DoesNotContain("dashboard", compose, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASiteHasThePackStepsCheck()
    {
        var refused = await Assert.ThrowsAnyAsync<Exception>(() =>
            Model.RunStepAsync("check-orders", builder => AddSite(builder, hasMemoryLimit: false), _ => Task.FromResult(true)));

        Assert.Contains("'orders-api' has no memory limit", $"{refused}", StringComparison.Ordinal);
        Assert.True(await Model.RunStepAsync("check-orders", builder => AddSite(builder), _ => Task.FromResult(true)));
    }

    // A job marked after the site is added must not be restarted forever.
    [Fact]
    public async Task AJobMarkedAfterTheSiteIsAddedIsNotRestarted()
    {
        var compose = (await Model.PublishAsync(builder =>
        {
            var job = builder.AddDotnetProject(Job, Model.MigrationsProject);
            AddSite(builder);
            job.PublishAsComposeJob(ComposeJobStart.OnDeploy);
        }))[ComposeFile];

        Assert.Contains("restart: \"no\"", ComposeService(compose, Job), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASiteCanAnswerForAHostNameOfTheAppHostsOwn()
    {
        var compose = (await Model.PublishAsync(builder =>
            builder.AddComposeSite(Site, builder.AddDotnetProject(Api, Model.ApiProject), builder.AddParameter("shop-host"))))[ComposeFile];

        Assert.Contains("AllowedHosts: \"${SHOP_HOST}\"", compose, StringComparison.Ordinal);
        Assert.DoesNotContain("SITE_HOST", compose, StringComparison.Ordinal);
    }

    // Aspire would ask for the host name on each run.
    [Fact]
    public void WhenTheAppHostRunsNothingIsAdded()
    {
        var builder = Model.CreateBuilder();
        var api = builder.AddDotnetProject(Api, Model.ApiProject);
        var before = builder.Resources.Select(resource => resource.Name).ToList();

        var compose = builder.AddComposeSite(Site, api);

        Assert.NotNull(compose);
        Assert.Equal(before, builder.Resources.Select(resource => resource.Name));
    }

    [Fact]
    public void ANameTheServerWouldRefuseIsRefusedAlsoWhenTheAppHostRuns()
    {
        var builder = Model.CreateBuilder();

        Assert.Throws<ArgumentException>(() => builder.AddComposeSite("Orders", builder.AddDotnetProject(Api, Model.ApiProject)));
    }

    private static IResourceBuilder<DockerComposeEnvironmentResource> AddSite(IDistributedApplicationBuilder builder, bool hasMemoryLimit = true)
    {
        var api = builder.AddDotnetProject(Api, Model.ApiProject);
        if (hasMemoryLimit)
        {
            api.WithComposeMemoryLimit(512);
        }

        return builder.AddComposeSite(Site, api);
    }
}
