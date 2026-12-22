namespace Meadowlark.Foundation.Actors.Shop;

internal sealed record OrderId(Guid Value);

internal sealed record OrderLine(Sku Sku, int Quantity);

/// <summary>Places the order, which goes on after the reply; placing it again changes nothing.</summary>
internal sealed record Place(IReadOnlyList<OrderLine> Lines, decimal Total) : IRequest<OrderState>;

internal sealed record GetOrder : IQuestion<OrderState>;

internal sealed record StockReserved(Sku Sku);

internal sealed record StockRefused(Sku Sku);

internal sealed record PaymentAnswered(PaymentResult Result);

[WireProtocol<OrderId>("orders")]
internal union OrderMessage(Place, GetOrder, StockReserved, StockRefused, PaymentAnswered);

internal enum Phase
{
    New,
    Reserving,
    Paying,
    Confirmed,
    Cancelled,
}

/// <param name="Reserved">The lines whose stock is set aside.</param>
/// <param name="Note">The payment's receipt, or why the order was cancelled.</param>
internal sealed record OrderState(Phase Phase, IReadOnlyList<OrderLine> Lines, decimal Total, IReadOnlyList<Sku> Reserved, string? Note)
{
    public bool IsDone => Phase is Phase.Confirmed or Phase.Cancelled;
}
