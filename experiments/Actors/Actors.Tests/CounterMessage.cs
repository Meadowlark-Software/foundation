namespace Meadowlark.Foundation.Actors.Tests;

public sealed record Increment;

public sealed record GetCount(IReplyTo<int> ReplyTo);

public sealed record Fail(string Reason);

/// <summary>Holds the actor until <paramref name="Gate"/> completes, saying first that it has begun.</summary>
public sealed record Hold(TaskCompletionSource Begun, Task Gate);

public union CounterMessage(Increment, GetCount, Fail, Hold);
