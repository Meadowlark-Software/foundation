namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Put(int Coins);

/// <summary>Takes coins and replies, then fails if asked to.</summary>
public sealed record Take(int Coins, bool ThenFail) : IRequest<int>;

public sealed record Look : IQuestion<int>;

[WireProtocol<string>("purses")]
public union PurseMessage(Put, Take, Look);

public sealed record PurseState(int Coins, string? Owner);
