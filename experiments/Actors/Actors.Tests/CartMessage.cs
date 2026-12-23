namespace Meadowlark.Foundation.Actors.Tests;

public sealed record PutIn(int Count);

/// <summary>Sends all there is to another cart, or to the shelf.</summary>
public sealed record MoveTo(string Cart);

public sealed record Count : IQuestion<int>;

[WireProtocol<string>("carts")]
public union CartMessage(PutIn, MoveTo, Count);

[WireProtocol<string>("stores")]
public union ShelfMessage(PutIn);

public sealed record CartState(int Count);
