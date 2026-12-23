namespace Meadowlark.Foundation.Actors.Shop;

/// <summary>Sends the shop one more of a thing for each order that sold any.</summary>
[Reaction<Sku>("suppliers")]
internal sealed partial class Supplier : IReaction<OrderEvent>
{
    private readonly Sku _sku;

    public Supplier(Sku sku)
    {
        _sku = sku;
    }

    public static IEnumerable<Sku> KeysOf(OrderEvent given) => given is OrderConfirmed confirmed ? confirmed.Lines.Select(line => line.Sku) : [];

    private void Handle(OrderEvent given, ISavedContext context) => context.To(StockMessage.Kind, _sku).Restock(1);
}
