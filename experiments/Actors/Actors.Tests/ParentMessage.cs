namespace Meadowlark.Foundation.Actors.Tests;

public sealed record SpawnCounter(string Name, SpawnOptions Options, IReplyTo<IActorRef<CounterMessage>> ReplyTo);

public sealed record WatchCounter(IActorRef<CounterMessage> Counter, IReplyTo<Done> ReplyTo);

public sealed record StartTicking(TimeSpan Every, IReplyTo<Done> ReplyTo);

public sealed record Tick;

public sealed record GetTicks(IReplyTo<int> ReplyTo);

public sealed record Done;

public union ParentMessage(SpawnCounter, WatchCounter, StartTicking, Tick, GetTicks);
