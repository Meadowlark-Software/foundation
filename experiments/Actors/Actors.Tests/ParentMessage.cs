namespace Meadowlark.Foundation.Actors.Tests;

public sealed record SpawnCounter(string Name, SpawnOptions Options) : IRequest<IActorRef<CounterMessage>>;

public sealed record WatchCounter(IActorRef<CounterMessage> Counter) : IRequest<Done>;

public sealed record StartTicking(TimeSpan Every) : IRequest<Done>;

public sealed record Tick;

public sealed record GetTicks : IQuestion<int>;

public sealed record Done;

public union ParentMessage(SpawnCounter, WatchCounter, StartTicking, Tick, GetTicks);
