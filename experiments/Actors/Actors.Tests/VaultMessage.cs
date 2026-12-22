namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Fill(int Coins);

/// <summary>Sends coins to another vault, then fails if asked to.</summary>
public sealed record Move(string To, int Coins, bool ThenFail);

public sealed record GetReceived : IQuestion<IReadOnlyList<int>>;

[WireProtocol<string>("vaults")]
public union VaultMessage(Fill, Move, GetReceived);

/// <param name="Received">Each amount, taken ones negative, in the order they came.</param>
public sealed record VaultState(IReadOnlyList<int> Received);
