using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Hosting.DependencyInjection;

/// <summary>
/// Registers the hosting services, scheduled jobs and run-once jobs on a host's builder, as
/// <see cref="HostingServiceCollectionExtensions"/> does on its services, so a composition root registers everything on
/// the builder.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class HostingHostApplicationBuilderExtensions
{
    /// <summary>
    /// Registers the hosting services as
    /// <see cref="HostingServiceCollectionExtensions.AddHostingServices(Microsoft.Extensions.DependencyInjection.IServiceCollection)"/>
    /// does.
    /// </summary>
    public static IHostApplicationBuilder AddHostingServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHostingServices();
        return builder;
    }

    /// <summary>
    /// Adds a scheduled job as
    /// <see cref="HostingServiceCollectionExtensions.AddScheduledJob{TJob}(Microsoft.Extensions.DependencyInjection.IServiceCollection, JobSchedule)"/>
    /// does: <typeparamref name="TJob"/>, run on <paramref name="schedule"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The job type, or another job with the schedule's name, is already registered.</exception>
    public static IHostApplicationBuilder AddScheduledJob<TJob>(this IHostApplicationBuilder builder, JobSchedule schedule)
        where TJob : class, IScheduledJob
    {
        builder.Services.AddScheduledJob<TJob>(schedule);
        return builder;
    }

    /// <summary>
    /// Adds work the host does once and then stops, as
    /// <see cref="HostingServiceCollectionExtensions.AddRunOnceJob{TJob}(Microsoft.Extensions.DependencyInjection.IServiceCollection)"/>
    /// does.
    /// </summary>
    /// <exception cref="InvalidOperationException">A run-once job is already registered: the first to finish would stop the host.</exception>
    public static IHostApplicationBuilder AddRunOnceJob<TJob>(this IHostApplicationBuilder builder)
        where TJob : class, IRunOnceJob
    {
        builder.Services.AddRunOnceJob<TJob>();
        return builder;
    }
}
