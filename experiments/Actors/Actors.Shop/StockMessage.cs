namespace Meadowlark.Foundation.Actors.Shop;

internal sealed record Sku(string Code);

internal sealed record Restock(int Quantity);

/// <summary>Sets stock aside for an order, if there is enough, and replies whether there was.</summary>
internal sealed record Reserve(OrderId Order, int Quantity) : IRequest<bool>;

/// <summary>Puts back what was set aside for an order, if anything.</summary>
internal sealed record Release(OrderId Order);

/// <summary>Sends out what was set aside for an order.</summary>
internal sealed record Ship(OrderId Order);

internal sealed record GetStock : IQuestion<StockState>;

[WireProtocol<Sku>("stock")]
internal union StockMessage(Restock, Reserve, Release, Ship, GetStock);

internal sealed record Reservation(OrderId Order, int Quantity);

internal sealed record StockState(int Free, IReadOnlyList<Reservation> Reserved, int Shipped);
