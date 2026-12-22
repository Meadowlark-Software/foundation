using Meadowlark.Foundation.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Meadowlark.Foundation.Jobs.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register jobs on an <see cref="IServiceCollection"/>.</summary>
public static class JobsServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IJobBoard"/>, <see cref="IStepTimer"/>, an <see cref="IJobLock"/> that grants every job to this
    /// process, and <see cref="TimeProvider.System"/>, unless they are already registered. Also registers the job telemetry
    /// and the <see cref="JobSettings"/> options.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>
    /// <see cref="JobSettings"/> are read from the <see cref="JobSettings.SectionName"/> configuration section and validated
    /// at startup. The host fails to start if a setting names a job that is not registered, if an <c>Enabled</c> value is
    /// not a Boolean, or if a timing is not a valid time, is negative, or is a retry of zero.
    /// <para>
    /// The <c>Meadowlark.Foundation.Jobs</c> meter counts passes in <c>meadowlark.job.passes</c>, tagged by <c>job</c> and
    /// <c>outcome</c> (<c>succeeded</c> or <c>failed</c>), and records their duration in seconds in
    /// <c>meadowlark.job.pass.duration</c>.
    /// </para>
    /// <para>
    /// The activity source of the same name traces each pass as a span named for the job, such as
    /// <c>job market-sweeper</c>, with the same tags. A failed pass's span has an error status and the exception.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddJobsServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IJobRecorder, InMemoryJobRecorder>();
        services.TryAddSingleton<IJobBoard, RecordedJobBoard>();
        services.TryAddSingleton<IStepTimer, AsyncLocalStepTimer>();
        services.TryAddSingleton<IJobLock, UncontestedJobLock>();
        services.TryAddSingleton<JobTelemetry>();
        services.AddOptions<JobSettings>().ValidateOnStart();
        services.TryAddTransient<IOptionsFactory<JobSettings>, ConfiguredJobSettingsFactory>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<JobSettings>, JobSettingsValidator>());
        return services;
    }

    /// <summary>
    /// Registers a scheduled job as a scoped service, with a hosted service that runs it. Also calls
    /// <see cref="AddJobsServices"/>.
    /// </summary>
    /// <typeparam name="TJob">The job type.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="schedule">How the job runs.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TJob"/>, or another job with the same name, is already registered.</exception>
    /// <remarks>While <see cref="ApiDocumentBuild"/> is running, the job is registered but never runs.</remarks>
    public static IServiceCollection AddScheduledJob<TJob>(this IServiceCollection services, JobSchedule schedule)
        where TJob : class, IScheduledJob =>
        services.AddScheduledJob<TJob>(schedule, ApiDocumentBuild.IsRunning);

    internal static IServiceCollection AddScheduledJob<TJob>(this IServiceCollection services, JobSchedule schedule, bool writingApiDocument)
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

        services.AddJobsServices();
        services.AddSingleton(schedule);
        // The Jobs settings may change the schedule's timings; the board, the host and the runner all see the result.
        services.AddSingleton(provider => new JobRegistration<TJob>(provider.GetRequiredService<IOptions<JobSettings>>().Value.ScheduleOf(schedule)));
        services.AddScoped<TJob>();
        services.AddSingleton<JobRunner<TJob>>();

        // That build starts the host only to read the endpoints, and a job would reach what it works on, such as a
        // database, which the build has none of.
        if (!writingApiDocument)
        {
            services.AddHostedService<JobHost<TJob>>();
        }

        return services;
    }

    /// <summary>
    /// Registers a job as a scoped service, with a hosted service that runs it once and then stops the host.
    /// </summary>
    /// <typeparam name="TJob">The job type.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <exception cref="InvalidOperationException">A run-once job is already registered.</exception>
    /// <remarks>
    /// The <c>Meadowlark.Foundation.Jobs</c> activity source traces the run as a span named for the job type, such as
    /// <c>job ApplyMigrations</c>, tagged by <c>job</c> and <c>outcome</c>.
    /// </remarks>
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

        services.TryAddSingleton<JobTelemetry>();
        services.AddScoped<TJob>();
        services.AddHostedService<RunOnceHost<TJob>>();
        return services;
    }
}
