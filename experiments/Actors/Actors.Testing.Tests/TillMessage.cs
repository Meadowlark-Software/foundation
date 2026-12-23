namespace Meadowlark.Foundation.Actors.Testing.Tests;

public sealed record SaleV1(int Coins);

/// <summary>What was sold for how much. Before, it was not known what.</summary>
public sealed record Sale(string What, int Coins) : IUpgradedFrom<SaleV1, Sale>
{
    public static Sale From(SaleV1 old) => new("something", old.Coins);
}

public sealed record TillStateV1(int Coins);

public sealed record TillStateV2(IReadOnlyList<SaleV1> Sales) : IUpgradedFrom<TillStateV1, TillStateV2>
{
    public static TillStateV2 From(TillStateV1 old) => new([new SaleV1(old.Coins)]);
}

/// <summary>The sales of a till, which first kept only their sum, and then a list of sums.</summary>
public sealed record TillState(IReadOnlyList<Sale> Sales, bool IsOpen) : IUpgradedFrom<TillStateV2, TillState>
{
    public static TillState From(TillStateV2 old) => new([.. old.Sales.Select(Sale.From)], IsOpen: true);
}

public sealed record Sell(Sale Sale);

public sealed record GetSales : IQuestion<TillState>;

[WireProtocol<string>("tills")]
public union TillMessage(Sell, GetSales);

public sealed record SoldV1(int Coins);

public sealed record Sold(Sale Sale) : IUpgradedFrom<SoldV1, Sold>
{
    public static Sold From(SoldV1 old) => new(new Sale("something", old.Coins));
}

[EventStream<string>("till-events")]
public union TillEvent(Sold);

public sealed record GetTakings : IQuestion<int>;

[Projection<string>("takings")]
public union TakingsMessage(GetTakings);

public sealed record TakingsState(int Coins);
