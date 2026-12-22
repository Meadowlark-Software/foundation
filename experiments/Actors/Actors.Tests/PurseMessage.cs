namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Put(int Coins);

/// <summary>Takes coins and replies, then fails if asked to.</summary>
public sealed record Take(int Coins, bool ThenFail, IReplyTo<int> ReplyTo);

public sealed record Look(IReplyTo<int> ReplyTo);

/// <summary>Starts a counter, then fails.</summary>
public sealed record SpawnThenFail(TaskCompletionSource<IActorRef<CounterMessage>> Spawned);

public union PurseMessage(Put, Take, Look, SpawnThenFail);

public sealed record PurseState(int Coins, string? Owner);
