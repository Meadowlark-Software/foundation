namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>A worker that a node serves, and that has a timer or a child when it is told to.</summary>
internal sealed partial class Dozer : IActor<DozerMessage>
{
    private readonly EventLog _log;

    public Dozer(EventLog log)
    {
        _log = log;
    }

    public ValueTask OnSignal(Signal signal, IActorContext<DozerMessage> context)
    {
        _log.Record(context.Self.Path, signal);
        return ValueTask.CompletedTask;
    }

    private static void Handle(NudgeLater later, IActorContext<DozerMessage> context) =>
        context.Schedule(new Nudge(), TimeSpan.FromMilliseconds(later.Milliseconds));

    private void Handle(Nudge nudge, IActorContext<DozerMessage> context) => _log.Add($"{context.Self.Path} nudged");

    private void Handle(StartChild start, IActorContext<DozerMessage> context) => context.Spawn("child", () => new Counter(_log));
}
