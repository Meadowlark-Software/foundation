using System.Diagnostics.Metrics;
using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Hosting.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

/// <summary>Registers a context's outbox, its delivery job, and the events it carries.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class OutboxServiceCollectionExtensions
{
    /// <summary>
    /// Adds an outbox to <typeparamref name="TContext"/>: <see cref="IOutbox{TContext}"/> and
    /// <see cref="IStuckOutboxMessages{TContext}"/>, scoped, and a scheduled job,
    /// named <see cref="OutboxSettings.JobName"/>, that delivers its events. The context's model must call
    /// <see cref="OutboxModelBuilderExtensions.HasOutbox"/>. Add each event type with
    /// <see cref="AddOutboxEvent{TContext, TEvent, THandler}"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context already has an outbox, or <see cref="OutboxSettings.MaxAttempts"/> is below 1.</exception>
    public static IServiceCollection AddOutbox<TContext>(this IServiceCollection services, OutboxSettings settings)
        where TContext : DbContext
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(OutboxEvents<TContext>)))
        {
            throw new InvalidOperationException($"{typeof(TContext).Name} already has an outbox.");
        }

        if (settings.MaxAttempts < 1)
        {
            throw new InvalidOperationException($"{typeof(TContext).Name}'s outbox has MaxAttempts {settings.MaxAttempts}; it must be at least 1.");
        }

        services.AddSingleton(new OutboxEvents<TContext>(settings));
        services.AddScoped<IOutbox<TContext>, ChangeTrackerOutbox<TContext>>();
        services.AddScoped<IStuckOutboxMessages<TContext>, ContextStuckOutboxMessages<TContext>>();
        services.TryAddSingleton<OutboxMetrics>();
        services.AddScheduledJob<OutboxDeliveryJob<TContext>>(new JobSchedule
        {
            Name = settings.JobName,
            Description = $"Delivers the events {typeof(TContext).Name} saves to its outbox.",
            RetryAfterFailure = settings.PollInterval,
        });
        return services;
    }

    /// <summary>
    /// Has <typeparamref name="TContext"/>'s outbox carry <typeparamref name="TEvent"/>, stored under
    /// <paramref name="name"/> and delivered to <typeparamref name="THandler"/>, scoped. The name is kept in each row,
    /// so it stays the same when the type is renamed.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The context has no outbox, or already carries the event type or another type with the name.
    /// </exception>
    public static IServiceCollection AddOutboxEvent<TContext, TEvent, THandler>(this IServiceCollection services, string name)
        where TContext : DbContext
        where TEvent : class
        where THandler : class, IOutboxHandler<TEvent>
    {
        var events = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(OutboxEvents<TContext>))?.ImplementationInstance as OutboxEvents<TContext>
            ?? throw new InvalidOperationException($"{typeof(TContext).Name} has no outbox; call AddOutbox<{typeof(TContext).Name}> first.");

        events.Add(typeof(TEvent), name);
        services.TryAddScoped<IOutboxHandler<TEvent>, THandler>();
        services.AddScoped<IOutboxRoute<TContext>, HandlerOutboxRoute<TContext, TEvent>>();
        return services;
    }
}
