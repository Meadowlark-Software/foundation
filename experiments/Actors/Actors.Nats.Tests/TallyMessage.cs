namespace Meadowlark.Foundation.Actors.Nats.Tests;

public sealed record Add(int Amount);

/// <summary>Fails the first time each actor is given it, then counts.</summary>
public sealed record AddOnSecondTry(int Amount);

public sealed record GetTotal : IQuestion<int>;

public sealed record TallyState(int Total);

[WireProtocol<string>("tallies")]
public union TallyMessage(Add, AddOnSecondTry, GetTotal);
