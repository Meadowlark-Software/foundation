namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Has the pledge be paid in an hour, or not after all if it is negative.</summary>
public sealed record Promise(int Coins);

public sealed record Pay(int Coins);

public sealed record GetPaid : IQuestion<int>;

[WireProtocol<string>("pledges")]
public union PledgeMessage(Promise, Pay, GetPaid);

public sealed record PledgeState(int Paid);
