using Meadowlark.Foundation.Hosting;
using Meadowlark.Foundation.Jobs;
using Meadowlark.Foundation.Jobs.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

// Static because extension methods must be.

/// <summary>Provides extension methods that register a context's outbox, its delivery job, and its events.</summary>
public static class OutboxServiceCollectionExtensions
{
    /// <summary>
    /// Adds an outbox to <typeparamref name="TContext"/>: scoped <see cref="IOutbox{TContext}"/> and
    /// <see cref="IStuckOutboxMessages{TContext}"/>, and a scheduled job named <see cref="OutboxSettings.JobName"/> that
    /// delivers the events.
    /// </summary>
    /// <typeparam name="TContext">The context to add the outbox to.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="settings">The outbox settings.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">The context already has an outbox, or a value of <paramref name="settings"/> is out of range.</exception>
    /// <remarks>
    /// <para>
    /// The context's model must call <see cref="OutboxModelBuilderExtensions.HasOutbox"/>. Add each event type with
    /// <see cref="AddOutboxEvent{TContext, TEvent, THandler}"/>.
    /// </para>
    /// <para>
    /// Each pass of the job reads up to <see cref="OutboxSettings.BatchSize"/> due events, oldest first, passes each to
    /// its <see cref="IOutboxHandler{TEvent}"/>, and deletes it. When the service runs in more than one process, add
    /// <c>AddPostgresJobLock</c> so only one process delivers.
    /// </para>
    /// <para>
    /// The <c>Meadowlark.Foundation.Persistence.Postgres</c> meter counts deliveries in
    /// <c>meadowlark.outbox.deliveries</c>, tagged by <c>outbox</c>, <c>event</c>, and <c>outcome</c> (<c>delivered</c>,
    /// <c>failed</c>, or <c>stuck</c>), and records in <c>meadowlark.outbox.delivery.wait</c> how long each delivered
    /// event waited, in seconds.
    /// </para>
    /// <para>
    /// The activity source of the same name traces each delivery as a span named for the event, such as
    /// <c>deliver order-placed</c>, with the same tags, within the span of the job's pass.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddOutbox<TContext>(this IServiceCollection services, OutboxSettings settings)
        where TContext : DbContext
    {
        if (services.Any(descriptor => descriptor.ServiceType == typeof(OutboxEvents<TContext>)))
        {
            throw new InvalidOperationException($"{typeof(TContext).Name} already has an outbox.");
        }

        var check = new SettingsCheck($"{typeof(TContext).Name}:Outbox");
        settings.Check(check);
        SettingsCheck.ThrowIfAny(check);

        services.AddSingleton(new OutboxEvents<TContext>(settings));
        services.AddScoped<IOutbox<TContext>, ChangeTrackerOutbox<TContext>>();
        services.AddScoped<IStuckOutboxMessages<TContext>, ContextStuckOutboxMessages<TContext>>();
        services.TryAddSingleton<OutboxTelemetry>();
        services.AddScheduledJob<OutboxDeliveryJob<TContext>>(new JobSchedule
        {
            Name = settings.JobName,
            Description = $"Delivers the events {typeof(TContext).Name} saves to its outbox.",
            RetryAfterFailure = settings.PollInterval,
        });
        return services;
    }

    /// <summary>
    /// Adds <typeparamref name="TEvent"/> to <typeparamref name="TContext"/>'s outbox, stored under
    /// <paramref name="name"/> and delivered to <typeparamref name="THandler"/>.
    /// </summary>
    /// <typeparam name="TContext">The context whose outbox carries the event.</typeparam>
    /// <typeparam name="TEvent">The type of the event.</typeparam>
    /// <typeparam name="THandler">The handler the event is delivered to, registered as scoped.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="name">The name the event type is stored under.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// The context has no outbox, or already carries the event type or another type with the name.
    /// </exception>
    /// <remarks>
    /// Each event is stored as JSON under the name. Keep the name when you rename the type, or the events already stored
    /// cannot be delivered.
    /// </remarks>
    public static IServiceCollection AddOutboxEvent<TContext, TEvent, THandler>(this IServiceCollection services, string name)
        where TContext : DbContext
        where TEvent : class
        where THandler : class, IOutboxHandler<TEvent>
    {
        var events = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(OutboxEvents<TContext>))?.ImplementationInstance as OutboxEvents<TContext>
            ?? throw new InvalidOperationException($"{typeof(TContext).Name} has no outbox. Call AddOutbox<{typeof(TContext).Name}> first.");

        events.Add(typeof(TEvent), name);
        services.TryAddScoped<IOutboxHandler<TEvent>, THandler>();
        services.AddScoped<IOutboxRoute<TContext>, HandlerOutboxRoute<TContext, TEvent>>();
        return services;
    }
}
