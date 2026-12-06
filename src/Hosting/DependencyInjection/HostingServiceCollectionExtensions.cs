using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Hosting.DependencyInjection;

/// <summary>Registers the hosting services, scheduled jobs and run-once jobs.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class HostingServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IJobBoard"/> and <see cref="IStepTimer"/> as singletons, an <see cref="IJobLock"/> that grants
    /// every job to this process, and <see cref="TimeProvider.System"/> as the clock, unless the container already has
    /// registrations for them; and the <see cref="JobSettings"/> options, checked at startup against the jobs registered.
    /// </summary>
    public static IServiceCollection AddHostingServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IJobRecorder, InMemoryJobRecorder>();
        services.TryAddSingleton<IJobBoard, RecordedJobBoard>();
        services.TryAddSingleton<IStepTimer, AsyncLocalStepTimer>();
        services.TryAddSingleton<IJobLock, UncontestedJobLock>();
        services.AddOptions<JobSettings>().ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<JobSettings>, JobSettingsValidator>());
        return services;
    }

    /// <summary>
    /// Reads <see cref="JobSettings"/> from the configuration's <see cref="JobSettings.SectionName"/> section, in both its
    /// forms, and calls <see cref="AddHostingServices"/>. A job is off when its name is in <c>Jobs:Off</c>, such as
    /// <c>Jobs:Off:0=market-sweeper</c>, or when its own <c>Jobs:&lt;name&gt;:Enabled</c> is false, such as
    /// <c>Jobs:market-sweeper:Enabled=false</c>.
    /// </summary>
    /// <remarks>
    /// The per-job form exists because .NET merges a list entry by entry: <c>Jobs:Off:0</c> in a later settings file
    /// replaces an earlier file's first entry, while each job's <c>Enabled</c> merges on its own. Other keys under a job's
    /// name are left alone. The host refuses to start when either form names a job that is not registered, or when an
    /// <c>Enabled</c> is neither true nor false. Use this instead of binding the section to <see cref="JobSettings"/>,
    /// which reads only <c>Jobs:Off</c>.
    /// </remarks>
    public static IHostApplicationBuilder AddJobSettings(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHostingServices();
        builder.Services.TryAddSingleton(new JobsConfiguration(builder.Configuration.GetSection(JobSettings.SectionName)));
        builder.Services.TryAddTransient<IOptionsFactory<JobSettings>, ConfiguredJobSettingsFactory>();
        return builder;
    }

    /// <summary>
    /// Adds a scheduled job: <typeparamref name="TJob"/> as a scoped service, run on <paramref name="schedule"/> by a hosted
    /// service and recorded on the one board. Calls <see cref="AddHostingServices"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The job type, or another job with the schedule's name, is already registered.</exception>
    public static IServiceCollection AddScheduledJob<TJob>(this IServiceCollection services, JobSchedule schedule)
        where TJob : class, IScheduledJob
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(JobRegistration<TJob>)))
        {
            throw new InvalidOperationException($"{typeof(TJob).Name} is already registered as a scheduled job; a job type runs on one schedule.");
        }

        if (services.Any(descriptor => descriptor.ImplementationInstance is JobSchedule other && other.Name == schedule.Name))
        {
            throw new InvalidOperationException($"A scheduled job named {schedule.Name} is already registered; give {typeof(TJob).Name} another name.");
        }

        services.AddHostingServices();
        services.AddSingleton(schedule);
        services.AddSingleton(new JobRegistration<TJob>(schedule));
        services.AddScoped<TJob>();
        services.AddSingleton<JobRunner<TJob>>();
        services.AddHostedService<JobHost<TJob>>();
        return services;
    }

    /// <summary>
    /// Adds work the host does once and then stops: <typeparamref name="TJob"/> as a scoped service, run by a hosted
    /// service.
    /// </summary>
    /// <exception cref="InvalidOperationException">A run-once job is already registered: the first to finish would stop the host.</exception>
    public static IServiceCollection AddRunOnceJob<TJob>(this IServiceCollection services)
        where TJob : class, IRunOnceJob
    {
        var existing = services.FirstOrDefault(descriptor =>
            descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(RunOnceHost<>));
        if (existing is not null)
        {
            throw new InvalidOperationException(
                $"{existing.ImplementationType?.GetGenericArguments()[0].Name} is already registered as the run-once job; a host has at most one, since the first to finish stops it.");
        }

        services.AddScoped<TJob>();
        services.AddHostedService<RunOnceHost<TJob>>();
        return services;
    }
}
