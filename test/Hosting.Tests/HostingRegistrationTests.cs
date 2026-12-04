using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Hosting.Jobs;
using Meadowlark.Foundation.Hosting.RunOnce;
using Meadowlark.Foundation.Hosting.Timing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class HostingRegistrationTests
{
    [Theory]
    [InlineData(typeof(IJobBoard), typeof(InMemoryJobBoard))]
    [InlineData(typeof(IStepTimer), typeof(AsyncLocalStepTimer))]
    public void EachServiceIsRegisteredAsASingletonType(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddHostingServices();

        var descriptor = Assert.Single(services, candidate => candidate.ServiceType == service);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(implementation, descriptor.ImplementationType);
    }

    [Fact]
    public void EachScheduledJobIsASingletonWithAHostOfItsOwnAndAllShareOneBoard()
    {
        var services = new ServiceCollection();

        services.AddScheduledJob<TestJob>();
        services.AddScheduledJob<JobHostPassTests.SlowJob>();

        Assert.Single(services, d => d.ServiceType == typeof(IJobBoard));
        Assert.Equal(ServiceLifetime.Singleton, Assert.Single(services, d => d.ServiceType == typeof(TestJob)).Lifetime);
        Assert.Equal(
            [typeof(JobHost<TestJob>), typeof(JobHost<JobHostPassTests.SlowJob>)],
            services.Where(d => d.ServiceType == typeof(IHostedService)).Select(d => d.ImplementationType));
    }

    [Fact]
    public void ARunOnceJobIsScopedAndRunByAHost()
    {
        var services = new ServiceCollection();

        services.AddRunOnceJob<RunOnceHostTests.Job>();

        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(RunOnceHostTests.Job)).Lifetime);
        Assert.Equal(typeof(RunOnceHost<RunOnceHostTests.Job>), Assert.Single(services, d => d.ServiceType == typeof(IHostedService)).ImplementationType);
    }
}
