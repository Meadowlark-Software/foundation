namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>What the shop has of one thing.</summary>
internal sealed partial class Stock : IActor<StockMessage>, IStateful<StockState>
{
    public StockState State { get; private set; } = new(0, [], 0);

    private void Handle(Restock restock) => State = State with { Free = State.Free + restock.Quantity };

    private bool Handle(Reserve reserve)
    {
        if (reserve.Quantity > State.Free)
        {
            return false;
        }

        State = State with
        {
            Free = State.Free - reserve.Quantity,
            Reserved = [.. State.Reserved, new Reservation(reserve.Order, reserve.Quantity)],
        };
        return true;
    }

    private void Handle(Release release) =>
        State = State with { Free = State.Free + ReservedFor(release.Order), Reserved = ReservedBut(release.Order) };

    private void Handle(Ship ship) =>
        State = State with { Shipped = State.Shipped + ReservedFor(ship.Order), Reserved = ReservedBut(ship.Order) };

    private StockState Handle(GetStock request) => State;

    private int ReservedFor(OrderId order) => State.Reserved.Where(each => each.Order == order).Sum(each => each.Quantity);

    private IReadOnlyList<Reservation> ReservedBut(OrderId order) => [.. State.Reserved.Where(each => each.Order != order)];
}
