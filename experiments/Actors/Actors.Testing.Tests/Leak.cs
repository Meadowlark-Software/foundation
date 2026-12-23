namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Adds up what was poured, wrongly: it counts in a way that no compiler sees is not only from its events.</summary>
internal sealed partial class Leak : IActor<FloorMessage>, IStateful<FloorState>, IProjection<SpoutEvent, string>
{
    [NotSaved]
    private int _handled;

    public FloorState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(SpoutEvent given) => given switch { Poured poured => [poured.From] };

    private void Handle(SpoutEvent given)
    {
        _handled++;
        State = new FloorState(State.Coins + _handled);
    }

    private int Handle(GetPoured request) => State.Coins;
}
