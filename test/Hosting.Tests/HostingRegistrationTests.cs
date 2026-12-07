using Meadowlark.Foundation.Hosting.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Meadowlark.Foundation.Hosting.Tests;

public sealed class HostingRegistrationTests
{
    [Theory]
    [InlineData(typeof(IJobBoard), typeof(RecordedJobBoard))]
    [InlineData(typeof(IStepTimer), typeof(AsyncLocalStepTimer))]
    [InlineData(typeof(IJobLock), typeof(UncontestedJobLock))]
    public void EachServiceIsRegisteredAsASingletonType(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddHostingServices();

        var descriptor = Assert.Single(services, candidate => candidate.ServiceType == service);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
        Assert.Equal(implementation, descriptor.ImplementationType);
    }

    [Fact]
    public void TheSystemClockIsUsedUnlessAnotherIsRegistered()
    {
        var fake = new FakeTimeProvider();
        var defaulted = new ServiceCollection().AddHostingServices();
        var chosen = new ServiceCollection().AddSingleton<TimeProvider>(fake).AddHostingServices();

        Assert.Same(TimeProvider.System, Assert.Single(defaulted, d => d.ServiceType == typeof(TimeProvider)).ImplementationInstance);
        Assert.Same(fake, Assert.Single(chosen, d => d.ServiceType == typeof(TimeProvider)).ImplementationInstance);
    }

    [Fact]
    public void TheJobSettingsAreReadByTheirOwnFactory()
    {
        var services = new ServiceCollection().AddHostingServices();

        Assert.Equal(
            typeof(ConfiguredJobSettingsFactory),
            Assert.Single(services, d => d.ServiceType == typeof(IOptionsFactory<JobSettings>)).ImplementationType);
    }

    [Fact]
    public void EachScheduledJobIsScopedWithAHostOfItsOwnAndAllShareOneBoard()
    {
        var services = new ServiceCollection();

        services.AddScheduledJob<TestJob>(TestJob.Schedule);
        services.AddScheduledJob<JobHostPassTests.SlowJob>(JobHostPassTests.SlowJob.Schedule);

        Assert.Single(services, d => d.ServiceType == typeof(IJobBoard));
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(TestJob)).Lifetime);
        Assert.Equal(
            [typeof(JobHost<TestJob>), typeof(JobHost<JobHostPassTests.SlowJob>)],
            services.Where(d => d.ServiceType == typeof(IHostedService)).Select(d => d.ImplementationType));
    }

    [Fact]
    public void AJobTypeRegisteredTwiceIsRefused()
    {
        var services = new ServiceCollection().AddScheduledJob<TestJob>(TestJob.Schedule);

        var error = Assert.Throws<InvalidOperationException>(() => services.AddScheduledJob<TestJob>(TestJob.Schedule with { Name = "again" }));

        Assert.Contains(nameof(TestJob), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoJobsWithOneNameAreRefused()
    {
        var services = new ServiceCollection().AddScheduledJob<TestJob>(TestJob.Schedule);

        var error = Assert.Throws<InvalidOperationException>(
            () => services.AddScheduledJob<JobHostPassTests.SlowJob>(JobHostPassTests.SlowJob.Schedule with { Name = TestJob.JobName }));

        Assert.Contains(TestJob.JobName, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ARunOnceJobIsScopedAndRunByAHost()
    {
        var services = new ServiceCollection();

        services.AddRunOnceJob<RunOnceHostTests.Job>();

        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, d => d.ServiceType == typeof(RunOnceHostTests.Job)).Lifetime);
        Assert.Equal(typeof(RunOnceHost<RunOnceHostTests.Job>), Assert.Single(services, d => d.ServiceType == typeof(IHostedService)).ImplementationType);
    }

    [Fact]
    public void ASecondRunOnceJobIsRefusedNamingTheFirst()
    {
        var services = new ServiceCollection().AddRunOnceJob<RunOnceHostTests.Job>();

        var error = Assert.Throws<InvalidOperationException>(() => services.AddRunOnceJob<RunOnceHostTests.OtherJob>());

        Assert.StartsWith($"{nameof(RunOnceHostTests.Job)} is already registered", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuildersFormsRegisterOnItsServicesAndReturnIt()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());

        var returned = builder.AddHostingServices()
            .AddScheduledJob<TestJob>(TestJob.Schedule)
            .AddRunOnceJob<RunOnceHostTests.Job>();

        Assert.Same(builder, returned);
        Assert.Single(builder.Services, d => d.ServiceType == typeof(IJobBoard));
        Assert.Equal(
            [typeof(JobHost<TestJob>), typeof(RunOnceHost<RunOnceHostTests.Job>)],
            builder.Services.Where(d => d.ServiceType == typeof(IHostedService)).Select(d => d.ImplementationType));
    }

    [Fact]
    public void TheBuildersFormsRefuseWhatTheServicesFormsRefuse()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings())
            .AddScheduledJob<TestJob>(TestJob.Schedule)
            .AddRunOnceJob<RunOnceHostTests.Job>();

        Assert.Throws<InvalidOperationException>(() => builder.AddScheduledJob<TestJob>(TestJob.Schedule with { Name = "again" }));
        Assert.Throws<InvalidOperationException>(() => builder.AddRunOnceJob<RunOnceHostTests.OtherJob>());
    }
}
