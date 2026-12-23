namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Tells a shelf of each time that much was packed at once.</summary>
internal sealed partial class Alarm : IActor<AlarmMessage>, IStateful<AlarmState>, IReaction<BoxEvent, string>
{
    private readonly IActorNode _node;

    public Alarm(IActorNode node)
    {
        _node = node;
    }

    public AlarmState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(BoxEvent given) => given is Packed { Count: >= 10 } ? ["all"] : [];

    private void Handle(BoxEvent given, IActorContext<AlarmMessage> context)
    {
        State = new AlarmState(State.Alarms + 1);
        context.Send(_node.Get(ShelfMessage.Kind, "alarms"), new PutIn(1));
    }

    private int Handle(GetAlarms request) => State.Alarms;
}
