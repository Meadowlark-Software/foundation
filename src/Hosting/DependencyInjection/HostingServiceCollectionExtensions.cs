using Meadowlark.Foundation.Hosting.Jobs;
using Meadowlark.Foundation.Hosting.RunOnce;
using Meadowlark.Foundation.Hosting.Timing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Hosting.DependencyInjection;

/// <summary>Registers the hosting services, scheduled jobs and run-once jobs.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class HostingServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IJobBoard"/> and <see cref="IStepTimer"/> as singletons, unless the container already has
    /// registrations for them, and the <see cref="JobSettings"/> options. Both need a <see cref="TimeProvider"/> that the
    /// composition root registers.
    /// </summary>
    public static IServiceCollection AddHostingServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IJobBoard, InMemoryJobBoard>();
        services.TryAddSingleton<IStepTimer, AsyncLocalStepTimer>();
        services.AddOptions<JobSettings>();
        return services;
    }

    /// <summary>
    /// Adds a scheduled job: <typeparamref name="TJob"/> as a singleton, run by a hosted service and recorded on the one
    /// board. Calls <see cref="AddHostingServices"/>.
    /// </summary>
    public static IServiceCollection AddScheduledJob<TJob>(this IServiceCollection services)
        where TJob : class, IScheduledJob
    {
        services.AddHostingServices();
        services.AddSingleton<TJob>();
        services.AddHostedService<JobHost<TJob>>();
        return services;
    }

    /// <summary>
    /// Adds work the host does once and then stops: <typeparamref name="TJob"/> as a scoped service, run by a hosted
    /// service. A host has at most one, since the first to finish stops the host.
    /// </summary>
    public static IServiceCollection AddRunOnceJob<TJob>(this IServiceCollection services)
        where TJob : class, IRunOnceJob
    {
        services.AddScoped<TJob>();
        services.AddHostedService<RunOnceHost<TJob>>();
        return services;
    }
}
