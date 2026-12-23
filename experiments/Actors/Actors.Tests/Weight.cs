namespace Meadowlark.Foundation.Actors.Tests;

/// <summary>Lists what was packed under a label, and fails for as long as the test says.</summary>
internal sealed partial class Weight : IProjection<BoxEvent, WeightMessage, WeightState>
{
    public WeightState State { get; private set; } = new(string.Empty);

    public static IEnumerable<string> KeysOf(BoxEvent given) => given is Packed { Label: { } label } ? [label] : [];

    private void Handle(BoxEvent given)
    {
        if (given is Packed packed)
        {
            HeldEventTests.Check(packed);
            State = new WeightState($"{State.Counts}{packed.Count} ");
        }
    }

    private string Handle(GetWeights question) => State.Counts;
}
