namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Rings on each event, and keeps nothing.</summary>
internal sealed partial class Bell : IActor<BellMessage>, IReaction<BoxEvent, string>
{
    private readonly Action _ring;

    public Bell(Action ring)
    {
        _ring = ring;
    }

    public static IEnumerable<string> KeysOf(BoxEvent given) => ["bell", "bell"];

    private void Handle(BoxEvent given) => _ring();
}
