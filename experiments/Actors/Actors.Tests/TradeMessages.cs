namespace Meadowlark.Foundation.Actors.Tests;

public enum SellerWay
{
    /// <summary>Returns the reply.</summary>
    Return,

    /// <summary>Keeps the channel, and never replies.</summary>
    Keep,

    /// <summary>Has work beside the actor reply.</summary>
    Run,

    /// <summary>Has another seller reply.</summary>
    Forward,
}

/// <summary>Sells an item, whose receipt says how many were sold before.</summary>
public sealed record Sell(string Item, SellerWay Way) : IRequest<string>;

[WireProtocol<string>("sellers")]
public union SellerMessage(Sell);

public sealed record SellerState(int Sold);

/// <summary>Sends for an item.</summary>
public sealed record Buy(string From, string Item, SellerWay Way);

public sealed record GetReceipts : IQuestion<IReadOnlyList<string>>;

[WireProtocol<string>("buyers")]
public union BuyerMessage(Buy, GetReceipts);

public sealed record BuyerState(IReadOnlyList<string> Receipts);
