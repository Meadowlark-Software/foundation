using System.Text.Json;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Reads an event of type <typeparamref name="TEvent"/> from its JSON and passes it to its handler.</summary>
internal sealed class HandlerOutboxRoute<TContext, TEvent> : IOutboxRoute<TContext>
    where TEvent : class
{
    private readonly IOutboxHandler<TEvent> _handler;

    public HandlerOutboxRoute(IOutboxHandler<TEvent> handler)
    {
        _handler = handler;
    }

    public Type EventType => typeof(TEvent);

    public Task DeliverAsync(string payload, CancellationToken cancellationToken)
    {
        var message = JsonSerializer.Deserialize<TEvent>(payload, OutboxJson.Options)
            ?? throw new InvalidOperationException($"The outbox holds a null {typeof(TEvent).Name}.");
        return _handler.HandleAsync(message, cancellationToken);
    }
}
