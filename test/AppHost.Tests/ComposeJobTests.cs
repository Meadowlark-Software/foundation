using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Docker;
using Aspire.Hosting.Dotnet;
using Meadowlark.Foundation.AppHost.Tests.Shared;
using static Meadowlark.Foundation.AppHost.Tests.Shared.PublishedText;

namespace Meadowlark.Foundation.AppHost.Tests;

public sealed class ComposeJobTests
{
    private const string Service = "orders";
    private const string Api = "orders-api";
    private const string Job = "orders-import";
    private const string Environment = "orders-env";
    private const string ComposeFile = "docker-compose.yaml";
    private const string NotRestarted = "restart:\"no\"";
    private const string Profiles = "profiles:";

    // Docker restarted every job but the migrations forever, because no service waits for the others to complete.
    [Fact]
    public async Task AJobIsNotRestartedAndAServiceBesideItIs()
    {
        var compose = await PublishAsync(job => job.PublishAsComposeJob(ComposeJobStart.OnDeploy));

        Assert.Contains(NotRestarted, Squeezed(ComposeService(compose, Job)), StringComparison.Ordinal);
        Assert.Contains("restart:\"unless-stopped\"", Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobRunOnEachDeployStartsWithTheServicesOnceTheMigrationsHaveSucceeded()
    {
        var job = Squeezed(ComposeService(await PublishAsync(job => job.PublishAsComposeJob(ComposeJobStart.OnDeploy)), Job));

        Assert.DoesNotContain(Profiles, job, StringComparison.Ordinal);
        Assert.Contains("orders-migrations:condition:\"service_completed_successfully\"", job, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AJobRunOnRequestIsInAProfileThatADeployDoesNotStart()
    {
        var compose = await PublishAsync(job => job.PublishAsComposeJob(ComposeJobStart.OnRequest));

        var job = Squeezed(ComposeService(compose, Job));
        Assert.Contains("profiles:-\"on-request\"", job, StringComparison.Ordinal);
        Assert.Contains(NotRestarted, job, StringComparison.Ordinal);
        Assert.DoesNotContain(Profiles, Squeezed(ComposeService(compose, Api)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARestartPolicyTheAppHostGivesAJobIsKeptWhicheverIsCalledFirst(bool jobFirst)
    {
        var compose = await PublishAsync(job =>
        {
            if (jobFirst)
            {
                job.PublishAsComposeJob(ComposeJobStart.OnDeploy);
            }

            job.PublishAsDockerComposeService((_, service) => service.Restart = "on-failure:3");
            if (!jobFirst)
            {
                job.PublishAsComposeJob(ComposeJobStart.OnDeploy);
            }
        });

        Assert.Contains("restart:\"on-failure:3\"", Squeezed(ComposeService(compose, Job)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublishedToAzureAJobIsPublishedAsItWouldBeWithoutTheCall()
    {
        Assert.Equal(await PublishToAzureAsync(_ => { }), await PublishToAzureAsync(job => job.PublishAsComposeJob(ComposeJobStart.OnRequest)));
    }

    [Fact]
    public async Task RunHereAJobIsUnchanged()
    {
        var builder = Model.CreateBuilder();
        builder.AddDockerComposeEnvironment(Environment);
        var job = builder.AddDotnetProject(Job, Model.ApiProject);
        var before = job.Resource.Annotations.ToList();

        job.PublishAsComposeJob(ComposeJobStart.OnRequest);
        await Model.StartingAsync(builder);

        Assert.All(before, annotation => Assert.Contains(annotation, job.Resource.Annotations));
        Assert.DoesNotContain(job.Resource.Annotations, annotation => annotation is DockerComposeServiceCustomizationAnnotation);
    }

    [Fact]
    public void AStartThatIsNotDefinedIsRefused()
    {
        var job = Model.CreateBuilder().AddDotnetProject(Job, Model.ApiProject);

        Assert.Throws<ArgumentOutOfRangeException>(() => job.PublishAsComposeJob((ComposeJobStart)2));
    }

    private static async Task<string> PublishAsync(Action<IResourceBuilder<DotnetProjectResource>> configure)
    {
        var files = await Model.PublishAsync(builder =>
        {
            builder.AddDockerComposeEnvironment(Environment).WithServicesRestartedUnlessStopped();
            var database = builder.AddServiceDatabase(Service, Model.MigrationsProject);
            builder.AddDotnetProject(Api, Model.ApiProject).WithServiceDatabase(database);
            configure(builder.AddDotnetProject(Job, Model.ApiProject).WithServiceDatabase(database));
        });

        return files[ComposeFile];
    }

    private static Task<IReadOnlyDictionary<string, string>> PublishToAzureAsync(Action<IResourceBuilder<DotnetProjectResource>> configure) =>
        Model.PublishAsync(builder =>
        {
            builder.AddAzureContainerAppEnvironment(Environment);
            configure(builder.AddDotnetProject(Job, Model.ApiProject));
        });
}
