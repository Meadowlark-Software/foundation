namespace Meadowlark.Foundation.Actors.Shop;

internal sealed record OrderId(Guid Value);

internal sealed record OrderLine(Sku Sku, int Quantity);

/// <summary>Places the order, which goes on after the reply; placing it again changes nothing.</summary>
internal sealed record Place(IReadOnlyList<OrderLine> Lines, decimal Total) : IRequest<OrderSummary>;

internal sealed record GetOrder : IQuestion<OrderSummary>;

/// <summary>Asks for the order once it is confirmed or cancelled, which may take long, so give the ask a long timeout.</summary>
internal sealed record WhenDone : IRequest<OrderSummary>;

/// <summary>Has a finished order be forgotten, so that the store does not grow with each there ever was.</summary>
internal sealed record Expire;

[WireProtocol<OrderId>("orders")]
internal union OrderMessage(Place, GetOrder, WhenDone, Expire);

internal enum Phase
{
    New,
    Reserving,
    Paying,
    Confirmed,
    Cancelled,
}

/// <param name="Reserved">The lines whose stock is set aside.</param>
/// <param name="Note">As in <see cref="OrderSummary"/>.</param>
/// <param name="Waiting">Who is told once the order is done.</param>
internal sealed record OrderState(
    Phase Phase, IReadOnlyList<OrderLine> Lines, decimal Total, IReadOnlyList<Sku> Reserved, string? Note, IReadOnlyList<Asker<OrderSummary>> Waiting)
{
    /// <summary>Gets the state of an order not placed yet, or forgotten.</summary>
    /// <remarks>Static: it cannot change.</remarks>
    public static OrderState New { get; } = new(Phase: Phase.New, Lines: [], Total: 0m, Reserved: [], Note: null, Waiting: []);

    public bool IsDone => Phase is Phase.Confirmed or Phase.Cancelled;

    public OrderSummary Summary => new(Phase, Lines, Note);
}

/// <summary>What others see of an order.</summary>
/// <param name="Note">The payment's receipt, or why the order was cancelled.</param>
internal sealed record OrderSummary(Phase Phase, IReadOnlyList<OrderLine> Lines, string? Note);
