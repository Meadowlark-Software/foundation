namespace Meadowlark.Foundation.Actors.Tests;

[Actor]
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

    private void Handle(SpawnCounter spawn, IActorContext<ParentMessage> context) =>
        spawn.ReplyTo.Reply(context.Spawn(spawn.Name, () => new Counter(_log), spawn.Options));

    private static void Handle(WatchCounter watch, IActorContext<ParentMessage> context)
    {
        context.Watch(watch.Counter);
        watch.ReplyTo.Reply(new Done());
    }

    private static void Handle(StartTicking start, IActorContext<ParentMessage> context)
    {
        context.Schedule(new Tick(), start.Every, start.Every);
        start.ReplyTo.Reply(new Done());
    }

    private void Handle(Tick tick) => _ticks++;

    private void Handle(GetTicks request) => request.ReplyTo.Reply(_ticks);
}
