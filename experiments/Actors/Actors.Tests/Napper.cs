namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Counts nudges, and keeps the count while it is stopped.</summary>
internal sealed partial class Napper : ISavedActor<NapperMessage, NapperState>
{
    private readonly string _path;
    private readonly EventLog _log;

    public Napper(string key, EventLog log)
    {
        _path = $"/nappers/{key}";
        _log = log;
    }

    public NapperState State { get; private set; } = new(0);

    public ValueTask OnSignal(Signal signal, ISavedContext<NapperMessage> context)
    {
        _log.Record(_path, signal);
        return ValueTask.CompletedTask;
    }

    private static void Handle(NudgeAfterWork later, ISavedContext<NapperMessage> context) => context.Run(
        async stopping =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(later.Milliseconds), context.Time, stopping);
            return new Nudge();
        },
        nudge => nudge);

    private void Handle(Nudge nudge) => State = new NapperState(State.Nudges + 1);

    private int Handle(GetNudges request) => State.Nudges;
}
