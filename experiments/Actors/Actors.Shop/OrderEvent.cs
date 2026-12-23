namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>An order was paid, and what it reserved is on its way.</summary>
internal sealed record OrderConfirmed(IReadOnlyList<OrderLine> Lines, decimal Total);

/// <summary>An order came to nothing.</summary>
internal sealed record OrderCancelled(IReadOnlyList<OrderLine> Lines, string Why);

/// <summary>What became of each order, for whoever wants to know.</summary>
[EventStream<OrderId>("order-events")]
internal union OrderEvent(OrderConfirmed, OrderCancelled);
