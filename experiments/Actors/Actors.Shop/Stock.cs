namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>What the shop has of one thing.</summary>
internal sealed partial class Stock : IActor<StockMessage>, IStateful<StockState>
{
    private readonly IActorNode _node;
    private readonly Sku _sku;

    public Stock(IActorNode node, Sku sku)
    {
        _node = node;
        _sku = sku;
    }

    public StockState State { get; private set; } = new(0, [], 0);

    private void Handle(Restock restock) => State = State with { Free = State.Free + restock.Quantity };

    private void Handle(Reserve reserve, IActorContext<StockMessage> context)
    {
        var order = _node.Get(OrderMessage.Kind, reserve.Order);
        if (reserve.Quantity > State.Free)
        {
            context.Send(order, new StockRefused(_sku));
            return;
        }

        State = State with
        {
            Free = State.Free - reserve.Quantity,
            Reserved = [.. State.Reserved, new Reservation(reserve.Order, reserve.Quantity)],
        };
        context.Send(order, new StockReserved(_sku));
    }

    private void Handle(Release release) =>
        State = State with { Free = State.Free + ReservedFor(release.Order), Reserved = ReservedBut(release.Order) };

    private void Handle(Ship ship) =>
        State = State with { Shipped = State.Shipped + ReservedFor(ship.Order), Reserved = ReservedBut(ship.Order) };

    private StockState Handle(GetStock request) => State;

    private int ReservedFor(OrderId order) => State.Reserved.Where(each => each.Order == order).Sum(each => each.Quantity);

    private IReadOnlyList<Reservation> ReservedBut(OrderId order) => [.. State.Reserved.Where(each => each.Order != order)];
}
