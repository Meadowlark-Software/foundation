namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Tells a shelf of each time that much was packed at once.</summary>
internal sealed partial class Alarm : ISavedActor<AlarmMessage, AlarmState>, IReaction<BoxEvent>
{
    public AlarmState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(BoxEvent given) => given is Packed { Count: >= 10 } ? ["all"] : [];

    private void Handle(BoxEvent given, ISavedContext<AlarmMessage> context)
    {
        State = new AlarmState(State.Alarms + 1);
        context.To(ShelfMessage.Kind, "alarms").PutIn(1);
    }

    private int Handle(GetAlarms request) => State.Alarms;
}
