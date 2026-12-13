using Meadowlark.Foundation.Jobs.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Jobs.Tests;

public sealed class ApiDocumentBuildTests
{
    [Fact]
    public void InTheDocumentBuildAScheduledJobIsRegisteredButHasNoHost()
    {
        var services = new ServiceCollection();

        services.AddScheduledJob<TestJob>(TestJob.Schedule, writingApiDocument: true);

        Assert.Single(services, d => d.ServiceType == typeof(TestJob));
        Assert.Single(services, d => d.ServiceType == typeof(JobRegistration<TestJob>));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IHostedService));
    }

    [Fact]
    public void OutsideTheDocumentBuildAScheduledJobHasAHost()
    {
        var services = new ServiceCollection();

        services.AddScheduledJob<TestJob>(TestJob.Schedule, writingApiDocument: false);

        Assert.Equal(typeof(JobHost<TestJob>), Assert.Single(services, d => d.ServiceType == typeof(IHostedService)).ImplementationType);
    }

    [Fact]
    public async Task AHostInTheDocumentBuildStartsAndStopsWithoutRunningItsJobs()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddScheduledJob<TestJob>(TestJob.Schedule, writingApiDocument: true);
        using var host = builder.Build();

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);

        Assert.Empty(host.Services.GetRequiredService<IJobBoard>().Snapshot());
    }
}
