namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Sends the shop one more of a thing for each order that sold any.</summary>
internal sealed partial class Supplier : IActor<SupplierMessage>, IStateful<SupplierState>, IReaction<OrderEvent, Sku>
{
    private readonly IActorNode _node;
    private readonly Sku _sku;

    public Supplier(IActorNode node, Sku sku)
    {
        _node = node;
        _sku = sku;
    }

    public SupplierState State { get; private set; } = new(0);

    public static IEnumerable<Sku> KeysOf(OrderEvent given) => given is OrderConfirmed confirmed ? confirmed.Lines.Select(line => line.Sku) : [];

    private void Handle(OrderEvent given, IActorContext<SupplierMessage> context)
    {
        State = new SupplierState(State.Sent + 1);
        context.Send(_node.Get(StockMessage.Kind, _sku), new Restock(1));
    }
}
