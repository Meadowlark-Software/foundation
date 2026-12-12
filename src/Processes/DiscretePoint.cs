namespace Meadowlark.Foundation.Processes;

/// <summary>
/// A whole-pixel point, in whichever coordinate space its user names.
/// </summary>
/// <remarks>
/// Layer-boundary coordinates use this rather than a UI framework's type. Which space a value is in is the contract of
/// the member that takes it.
/// </remarks>
public readonly record struct DiscretePoint(int X, int Y)
{
    /// <summary>
    /// The point as <c>(x,y)</c>, which is how every log and every command line in this project spells one.
    /// </summary>
    /// <remarks>The generated <c>ToString</c> would leak <c>DiscretePoint { X = 60, Y = 0 }</c> into <c>--help</c>.</remarks>
    public override string ToString() => $"({X},{Y})";
}
