namespace Meadowlark.Foundation.Actors.Shop;

internal sealed record GetSales : IQuestion<Sales>;

[Projection<Sku>("item-sales")]
internal union ItemSalesMessage(GetSales);

/// <param name="Sold">How many were sold.</param>
/// <param name="Orders">How many orders sold any.</param>
/// <param name="Cancelled">How many orders of it were cancelled.</param>
internal sealed record Sales(int Sold, int Orders, int Cancelled);
