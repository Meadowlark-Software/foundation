namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>What was ever sold of one thing, worked out from the orders' events.</summary>
internal sealed partial class ItemSales : IActor<ItemSalesMessage>, IStateful<Sales>, IProjection<OrderEvent, Sku>
{
    private readonly Sku _sku;

    public ItemSales(Sku sku)
    {
        _sku = sku;
    }

    public Sales State { get; private set; } = new(0, 0, 0);

    public static IEnumerable<Sku> KeysOf(OrderEvent given) => given switch
    {
        OrderConfirmed confirmed => confirmed.Lines.Select(line => line.Sku),
        OrderCancelled cancelled => cancelled.Lines.Select(line => line.Sku),
    };

    private void Handle(OrderEvent given) => State = given switch
    {
        OrderConfirmed confirmed => State with
        {
            Sold = State.Sold + confirmed.Lines.Where(line => line.Sku == _sku).Sum(line => line.Quantity),
            Orders = State.Orders + 1,
        },
        OrderCancelled => State with { Cancelled = State.Cancelled + 1 },
    };

    private Sales Handle(GetSales request) => State;
}
