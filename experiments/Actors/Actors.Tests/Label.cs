namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Adds up all that was ever packed under a label.</summary>
internal sealed partial class Label : IActor<LabelMessage>, IStateful<LabelState>, IProjection<BoxEvent, string>
{
    public LabelState State { get; private set; } = new(0, 0);

    public static IEnumerable<string> KeysOf(BoxEvent given) => LabelOf(given) is { } label ? [label, label] : [];

    private void Handle(BoxEvent given) => State = new LabelState(
        given switch
        {
            Packed { Label: "poison" } => throw new InvalidOperationException("Poison is not counted."),
            Packed packed => State.Sum + packed.Count,
            Emptied emptied => State.Sum - emptied.Count,
        },
        State.Events + 1);

    private int Handle(GetSum request) => State.Sum;

    private static string? LabelOf(BoxEvent given) => given switch
    {
        Packed packed => packed.Label,
        Emptied emptied => emptied.Label,
    };
}
