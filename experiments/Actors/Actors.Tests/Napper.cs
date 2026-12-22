namespace Meadowlark.Foundation.Actors.Tests;

internal sealed partial class Napper : IActor<NapperMessage>, IStateful<NapperState>
{
    private readonly EventLog _log;

    public Napper(EventLog log)
    {
        _log = log;
    }

    public NapperState State { get; private set; } = new(0);

    public ValueTask OnSignal(Signal signal, IActorContext<NapperMessage> context)
    {
        _log.Record(context.Self.Path, signal);
        return ValueTask.CompletedTask;
    }

    private static void Handle(NudgeLater later, IActorContext<NapperMessage> context) =>
        context.Schedule(new Nudge(), TimeSpan.FromMilliseconds(later.Milliseconds));

    private static void Handle(NudgeAfterWork later, IActorContext<NapperMessage> context) => context.Run(
        async stopping =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(later.Milliseconds), context.Time, stopping);
            return new Nudge();
        },
        nudge => nudge);

    private void Handle(Nudge nudge) => State = new NapperState(State.Nudges + 1);

    private void Handle(StartChild start, IActorContext<NapperMessage> context) =>
        context.Spawn("child", () => new Counter(_log));

    private void Handle(GetNudges request) => request.ReplyTo.Reply(State.Nudges);
}
