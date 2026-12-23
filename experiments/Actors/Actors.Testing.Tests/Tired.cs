namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Adds up what was poured, but fails at its third event in a row unless it starts again in between.</summary>
internal sealed partial class Tired : IActor<FloorMessage>, IStateful<FloorState>, IProjection<SpoutEvent, string>
{
    [NotSaved]
    private int _handled;

    public FloorState State { get; private set; } = new(0);

    // Named twice, but given once.
    public static IEnumerable<string> KeysOf(SpoutEvent given) => ["floor", "floor"];

    private void Handle(SpoutEvent given)
    {
        _handled++;
        State = _handled < 3 ? new FloorState(State.Coins + 1) : throw new InvalidOperationException("Three is too many.");
    }

    private int Handle(GetPoured request) => State.Coins;
}
