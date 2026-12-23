using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Jobs.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register jobs on an <see cref="IHostApplicationBuilder"/>.</summary>
public static class JobsHostApplicationBuilderExtensions
{
    /// <summary>Registers the jobs services.</summary>
    /// <param name="builder">The host builder to add to.</param>
    /// <returns>The same host builder, for chaining.</returns>
    /// <remarks>
    /// See <see cref="JobsServiceCollectionExtensions.AddJobsServices(Microsoft.Extensions.DependencyInjection.IServiceCollection)"/>.
    /// </remarks>
    public static IHostApplicationBuilder AddJobsServices(this IHostApplicationBuilder builder)
    {
        builder.Services.AddJobsServices();
        return builder;
    }

    /// <summary>Registers a scheduled job.</summary>
    /// <typeparam name="TJob">The job type.</typeparam>
    /// <param name="builder">The host builder to add to.</param>
    /// <param name="schedule">The job's name, description, and timings.</param>
    /// <returns>The same host builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException"><typeparamref name="TJob"/>, or another job with the same name, is already registered.</exception>
    /// <remarks>
    /// See <see cref="JobsServiceCollectionExtensions.AddScheduledJob{TJob}(Microsoft.Extensions.DependencyInjection.IServiceCollection, JobSchedule)"/>.
    /// </remarks>
    public static IHostApplicationBuilder AddScheduledJob<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TJob>(this IHostApplicationBuilder builder, JobSchedule schedule)
        where TJob : class, IScheduledJob
    {
        builder.Services.AddScheduledJob<TJob>(schedule);
        return builder;
    }

    /// <summary>Registers a job that the host runs once before it stops.</summary>
    /// <typeparam name="TJob">The job type.</typeparam>
    /// <param name="builder">The host builder to add to.</param>
    /// <returns>The same host builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">A run-once job is already registered.</exception>
    public static IHostApplicationBuilder AddRunOnceJob<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TJob>(this IHostApplicationBuilder builder)
        where TJob : class, IRunOnceJob
    {
        builder.Services.AddRunOnceJob<TJob>();
        return builder;
    }
}
