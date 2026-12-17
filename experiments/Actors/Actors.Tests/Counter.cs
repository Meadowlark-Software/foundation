namespace Meadowlark.Foundation.Actors.Tests;

[Actor]
internal sealed partial class Counter : IActor<CounterMessage>
{
    private readonly EventLog _log;
    private int _count;

    public Counter(EventLog log)
    {
        _log = log;
    }

    public ValueTask OnSignal(Signal signal, IActorContext<CounterMessage> context)
    {
        _log.Record(context.Self.Path, signal);
        return ValueTask.CompletedTask;
    }

    private void Handle(Increment increment) => _count++;

    private void Handle(GetCount request) => request.ReplyTo.Reply(_count);

    private static void Handle(Fail fail) => throw new InvalidOperationException(fail.Reason);

    private static async ValueTask Handle(Hold hold)
    {
        hold.Begun.SetResult();
        await hold.Gate;
    }
}
