namespace Meadowlark.Foundation.Actors.Shop;

[WireProtocol<Sku>("suppliers")]
internal union SupplierMessage(OrderEvent);

internal sealed record SupplierState(int Sent);
