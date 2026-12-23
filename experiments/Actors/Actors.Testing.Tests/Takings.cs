namespace Meadowlark.Foundation.Actors.Testing.Tests;

/// <summary>Adds up what each thing was sold for.</summary>
internal sealed partial class Takings : IProjection<TillEvent, TakingsMessage, TakingsState>
{
    public TakingsState State { get; private set; } = new(0);

    public static IEnumerable<string> KeysOf(TillEvent given) => given switch { Sold sold => [sold.Sale.What] };

    private void Handle(TillEvent given) => State = given switch { Sold sold => new TakingsState(State.Coins + sold.Sale.Coins) };

    private int Handle(GetTakings question) => State.Coins;
}
