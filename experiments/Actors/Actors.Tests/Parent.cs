namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Parent : IActor<ParentMessage>
{
    private readonly EventLog _log;
    private int _ticks;

    public Parent(EventLog log)
    {
        _log = log;
    }

    public ValueTask OnSignal(Signal signal, IActorContext<ParentMessage> context)
    {
        _log.Record(context.Self.Path, signal);
        return ValueTask.CompletedTask;
    }

    private IActorRef<CounterMessage> Handle(SpawnCounter spawn, IActorContext<ParentMessage> context) =>
        context.Spawn(spawn.Name, () => new Counter(_log), spawn.Options);

    private static Done Handle(WatchCounter watch, IActorContext<ParentMessage> context)
    {
        context.Watch(watch.Counter);
        return new Done();
    }

    private static Done Handle(StartTicking start, IActorContext<ParentMessage> context)
    {
        context.Schedule(new Tick(), start.Every, start.Every);
        return new Done();
    }

    private void Handle(Tick tick) => _ticks++;

    private int Handle(GetTicks request) => _ticks;
}
