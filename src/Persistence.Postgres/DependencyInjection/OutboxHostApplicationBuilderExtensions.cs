using Meadowlark.Foundation.Persistence.Postgres.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;

/// <summary>
/// Registers a context's outbox and the events it carries on a host's builder, as
/// <see cref="OutboxServiceCollectionExtensions"/> does on its services, so a composition root registers everything on
/// the builder.
/// </summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class OutboxHostApplicationBuilderExtensions
{
    /// <summary>
    /// Adds an outbox to <typeparamref name="TContext"/> as
    /// <see cref="OutboxServiceCollectionExtensions.AddOutbox{TContext}(IServiceCollection, OutboxSettings)"/> does.
    /// </summary>
    /// <exception cref="InvalidOperationException">The context already has an outbox.</exception>
    public static IHostApplicationBuilder AddOutbox<TContext>(this IHostApplicationBuilder builder, OutboxSettings settings)
        where TContext : DbContext
    {
        builder.Services.AddOutbox<TContext>(settings);
        return builder;
    }

    /// <summary>
    /// Has <typeparamref name="TContext"/>'s outbox carry <typeparamref name="TEvent"/>, stored under
    /// <paramref name="name"/> and delivered to <typeparamref name="THandler"/>, as
    /// <see cref="OutboxServiceCollectionExtensions.AddOutboxEvent{TContext, TEvent, THandler}(IServiceCollection, string)"/>
    /// does.
    /// </summary>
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
