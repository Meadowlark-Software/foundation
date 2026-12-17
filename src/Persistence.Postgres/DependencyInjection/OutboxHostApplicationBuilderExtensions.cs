using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

// Static because extension methods must be.

/// <summary>
/// Provides extension methods that register a context's outbox and its events on a host builder, as
/// <see cref="OutboxServiceCollectionExtensions"/> does on a service collection.
/// </summary>
public static class OutboxHostApplicationBuilderExtensions
{
    /// <summary>
    /// Adds an outbox to <typeparamref name="TContext"/> as
    /// <see cref="OutboxServiceCollectionExtensions.AddOutbox{TContext}(IServiceCollection, OutboxSettings)"/> does.
    /// </summary>
    /// <typeparam name="TContext">The context to add the outbox to.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="settings">The outbox settings.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// The context already has an outbox, or a value of <paramref name="settings"/> is out of range.
    /// </exception>
    public static IHostApplicationBuilder AddOutbox<TContext>(this IHostApplicationBuilder builder, OutboxSettings settings)
        where TContext : DbContext
    {
        builder.Services.AddOutbox<TContext>(settings);
        return builder;
    }

    /// <summary>
    /// Adds an event type to <typeparamref name="TContext"/>'s outbox as
    /// <see cref="OutboxServiceCollectionExtensions.AddOutboxEvent{TContext, TEvent, THandler}(IServiceCollection, string)"/>
    /// does.
    /// </summary>
    /// <typeparam name="TContext">The context whose outbox carries the event.</typeparam>
    /// <typeparam name="TEvent">The type of the event.</typeparam>
    /// <typeparam name="THandler">The handler the event is delivered to.</typeparam>
    /// <param name="builder">The host application builder.</param>
    /// <param name="name">The name the event type is stored under.</param>
    /// <returns>The same builder, so calls can be chained.</returns>
    /// <exception cref="InvalidOperationException">
    /// The context has no outbox, or already carries the event type or another type with the name.
    /// </exception>
    public static IHostApplicationBuilder AddOutboxEvent<TContext, TEvent, THandler>(this IHostApplicationBuilder builder, string name)
        where TContext : DbContext
        where TEvent : class
        where THandler : class, IOutboxHandler<TEvent>
    {
        builder.Services.AddOutboxEvent<TContext, TEvent, THandler>(name);
        return builder;
    }
}
