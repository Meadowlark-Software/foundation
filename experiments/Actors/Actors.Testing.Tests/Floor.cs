namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Adds up all that was poured. A pour of 13 cannot be counted.</summary>
internal sealed partial class Floor : IActor<FloorMessage>, IStateful<FloorState>, IProjection<SpoutEvent, string>
{
    public FloorState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(SpoutEvent given) => ["floor"];

    private void Handle(SpoutEvent given) => State = given switch
    {
        Poured { Coins: 13 } => throw new InvalidOperationException("Thirteen is not counted."),
        Poured poured => new FloorState(State.Coins + poured.Coins),
    };

    private int Handle(GetPoured request) => State.Coins;
}
